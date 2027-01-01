namespace TimeTracker.Core.Abstractions;

public record RunningProcess(string ProcessName, string DisplayName, DateTime StartTimeUtc, string? Browser = null,
    bool WebsiteFromCache = false);

public interface IProcessWatcher
{
    /// <summary>Снимок текущего АКТИВНОГО окна. Работает мгновенно. Используется для трекинга.</summary>
    IReadOnlyCollection<RunningProcess> GetRunningProcesses();

    /// <summary>Список ВСЕХ запущенных процессов. Работает медленнее. Используется только для UI.</summary>
    IReadOnlyCollection<RunningProcess> GetAllProcesses();
}