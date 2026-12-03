using System.Diagnostics;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Infrastructure.ProcessWatcher;

public class WindowsProcessWatcher : IProcessWatcher
{
    private IReadOnlyCollection<RunningProcess>? _cache;
    private DateTime _cacheTime = DateTime.MinValue;
    private readonly object _lock = new();

    public IReadOnlyCollection<RunningProcess> GetRunningProcesses()
    {
        lock (_lock)
        {
            if (_cache != null && (DateTime.UtcNow - _cacheTime).TotalSeconds < 1.5)
                return _cache;

            List<RunningProcess> result = new List<RunningProcess>();

            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    var name = p.ProcessName.ToLowerInvariant();
                    var startTime = p.StartTime.ToUniversalTime();

                    // Пытаемся получить читаемое имя из описания exe
                    string displayName = name;
                    try
                    {
                        var fileDescription = p.MainModule?.FileVersionInfo?.FileDescription;
                        if (!string.IsNullOrWhiteSpace(fileDescription))
                            displayName = fileDescription;
                    }
                    catch
                    {
                        // MainModule может быть недоступен — оставляем имя процесса
                    }

                    result.Add(new RunningProcess(name, displayName, startTime));
                }
                catch { }
                finally { p.Dispose(); }
            }

            // Схлопываем дубликаты по имени процесса
            _cache = result
                .DistinctBy(x => x.ProcessName)
                .ToList();

            _cacheTime = DateTime.UtcNow;
            return _cache;
        }
    }
}