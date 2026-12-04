using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Infrastructure.ProcessWatcher;

public class WindowsProcessWatcher : IProcessWatcher
{
    private IReadOnlyCollection<RunningProcess>? _cache;
    private DateTime _cacheTime = DateTime.MinValue;
    private readonly object _lock = new();

    // --- P/Invoke для работы с окнами Windows ---
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    public IReadOnlyCollection<RunningProcess> GetRunningProcesses()
    {
        lock (_lock)
        {
            // Кэш остаётся, чтобы не дёргать API чаще, чем нужно (например, при вызове несколько раз за секунду)
            if (_cache != null && (DateTime.UtcNow - _cacheTime).TotalSeconds < 1.5)
                return _cache;

            IntPtr hWnd = GetForegroundWindow();
            if (hWnd == IntPtr.Zero)
            {
                _cache = Array.Empty<RunningProcess>();
                _cacheTime = DateTime.UtcNow;
                return _cache;
            }

            // Получаем ID процесса, которому принадлежит активное окно
            GetWindowThreadProcessId(hWnd, out uint processId);

            try
            {
                using Process process = Process.GetProcessById((int)processId);
                string processName = process.ProcessName.ToLowerInvariant();
                DateTime startTime = process.StartTime.ToUniversalTime();

                // Получаем заголовок окна
                StringBuilder sb = new StringBuilder(256);
                GetWindowText(hWnd, sb, sb.Capacity);
                string windowTitle = sb.ToString().Trim();

                // Формируем DisplayName: если заголовок есть, используем его, иначе имя процесса
                // Это позволит вам в будущем группировать либо по имени процесса (devenv), 
                // либо по точному заголовку окна ("Program.cs - Microsoft Visual Studio")
                string displayName = string.IsNullOrWhiteSpace(windowTitle)
                    ? process.ProcessName
                    : $"{process.ProcessName} | {windowTitle}";

                _cache = new[]
                {
                    new RunningProcess(processName, displayName, startTime)
                };
            }
            catch
            {
                // Процесс мог завершиться между получением hWnd и вызовом GetProcessById
                _cache = Array.Empty<RunningProcess>();
            }

            _cacheTime = DateTime.UtcNow;
            return _cache;
        }
    }
}