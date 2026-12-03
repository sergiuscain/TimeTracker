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
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    result.Add(new RunningProcess(
                        p.ProcessName.ToLowerInvariant(),
                        p.StartTime.ToUniversalTime()));
                }
                catch { }
                finally { p.Dispose(); }
            }

            _cache = result;
            _cacheTime = DateTime.UtcNow;
            return result;
        }
    }
}