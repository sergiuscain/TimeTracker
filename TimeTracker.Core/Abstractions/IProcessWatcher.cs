namespace TimeTracker.Core.Abstractions;

/// <summary>Один запущенный процесс, как его видит система.</summary>
public record RunningProcess(string ProcessName, string DisplayName, DateTime StartTimeUtc);

public interface IProcessWatcher
{
    /// <summary>Снимок текущих процессов. Имя нормализовано в нижний регистр.</summary>
    IReadOnlyCollection<RunningProcess> GetRunningProcesses();
}