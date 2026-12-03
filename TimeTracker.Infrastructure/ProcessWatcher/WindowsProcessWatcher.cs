using System.Diagnostics;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Infrastructure.ProcessWatcher;

public class WindowsProcessWatcher : IProcessWatcher
{
    public IReadOnlyCollection<RunningProcess> GetRunningProcesses()
    {
        List<RunningProcess> result = new List<RunningProcess>();
        var processes = Process.GetProcesses();

        foreach (var p in processes)
        {
            try
            {
                // StartTime для многих системных процессов бросает Win32Exception (Access denied)
                var startTime = p.StartTime.ToUniversalTime();
                var name = p.ProcessName.ToLowerInvariant();

                result.Add(new RunningProcess(name, startTime));
            }
            catch (Exception)
            {
                // Нет доступа к процессу — пропускаем. Это норма для системных/чужих процессов.
            }
            finally
            {
                p.Dispose();
            }
        }

        return result;
    }
}