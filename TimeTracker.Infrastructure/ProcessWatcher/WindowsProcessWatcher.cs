using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Services;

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

                string? websiteHost = TryGetWebsiteHost(hWnd, processName);
                if (websiteHost is not null)
                {
                    _cache = new[]
                    {
                        new RunningProcess(
                            $"{TrackedResource.WebsitePrefix}{websiteHost}",
                            websiteHost,
                            startTime)
                    };
                    _cacheTime = DateTime.UtcNow;
                    return _cache;
                }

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

    private static string? TryGetWebsiteHost(IntPtr windowHandle, string processName)
    {
        try
        {
            AutomationElement window = AutomationElement.FromHandle(windowHandle);
            AutomationElementCollection editControls = window.FindAll(
                TreeScope.Descendants,
                new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox)));
            string? fallbackHost = null;

            foreach (AutomationElement element in editControls)
            {
                if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out object valuePattern))
                    continue;

                string? value = ((ValuePattern)valuePattern).Current.Value;
                if (string.IsNullOrWhiteSpace(value) ||
                    !Uri.TryCreate(value, UriKind.Absolute, out Uri? address) ||
                    (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps) ||
                    !TrackedResource.TryGetWebsiteHost($"{TrackedResource.WebsitePrefix}{value}", out string host))
                {
                    continue;
                }

                string addressBarIdentity = $"{element.Current.AutomationId} {element.Current.Name}";
                if (ContainsAddressBarHint(addressBarIdentity))
                    return host;

                if (fallbackHost is null && IsKnownBrowser(processName))
                    fallbackHost = host;
            }

            return fallbackHost;
        }
        catch (COMException)
        {
            // UI Automation can fail while a browser window or its controls are changing.
        }
        catch (ElementNotAvailableException)
        {
            // The accessibility element may disappear during navigation.
        }
        catch (InvalidOperationException)
        {
            // Some browser accessibility providers invalidate elements during navigation.
        }
        catch (TimeoutException)
        {
            // A delayed accessibility provider must not block the monitoring loop.
        }

        return null;
    }

    private static bool IsKnownBrowser(string processName) =>
        processName is "chrome" or "msedge" or "firefox" or "browser" or "yandex" or
            "opera" or "opera_gx" or "brave" or "vivaldi" or "arc" or "waterfox" or
            "librewolf" or "tor" or "floorp" or "zen" or "sidekick" or "maxthon" or
            "avastbrowser" or "chromium" or "iexplore" or "palemoon" or "thorium" or
            "iridium" or "coc_coc";

    private static bool ContainsAddressBarHint(string identity) =>
        identity.Contains("url", StringComparison.OrdinalIgnoreCase) ||
        identity.Contains("address", StringComparison.OrdinalIgnoreCase) ||
        identity.Contains("omnibox", StringComparison.OrdinalIgnoreCase) ||
        identity.Contains("location", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyCollection<RunningProcess> GetAllProcesses()
    {
        List<RunningProcess> result = new List<RunningProcess>();

        foreach (Process p in System.Diagnostics.Process.GetProcesses())
        {
            try
            {
                // ОПТИМИЗАЦИЯ 1: Берем только процессы с графическим окном.
                // Это мгновенно отсекает системный мусор (svchost, services, csrss и т.д.)
                // и оставляет только реальные приложения (браузеры, IDE, игры, мессенджеры).
                if (p.MainWindowHandle == IntPtr.Zero)
                {
                    p.Dispose();
                    continue;
                }

                string name = p.ProcessName.ToLowerInvariant();
                DateTime startTime = p.StartTime.ToUniversalTime();

                string displayName = name;
                try
                {
                    // Пытаемся получить красивое имя. Для GUI-приложений MainModule обычно доступен.
                    string? fileDescription = p.MainModule?.FileVersionInfo?.FileDescription;
                    if (!string.IsNullOrWhiteSpace(fileDescription))
                    {
                        displayName = fileDescription;
                    }
                }
                catch
                {
                    // Если вдруг доступ запрещен, просто оставляем ProcessName
                }

                result.Add(new RunningProcess(name, displayName, startTime));
            }
            catch
            {
                // Процесс мог завершиться прямо во время итерации — просто игнорируем
            }
            finally
            {
                p.Dispose();
            }
        }

        // Сортируем по красивому имени для удобства поиска на фронте
        return result
            .DistinctBy(x => x.ProcessName)
            .OrderBy(x => x.DisplayName)
            .ToList();
    }
}