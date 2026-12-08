namespace TimeTracker.Core.Services;

public class ActiveProcessTracker
{
    public HashSet<string> PreviouslyActiveProcesses { get; set; } = new();
}