namespace TimeTracker.Core.Services;

public sealed record FocusStatus(DateTime? SampledAt = null, string? Resource = null,
    Guid? GroupId = null, string? Group = null, long Seconds = 0, DateTime? LastTrackedAt = null, bool Pending = false);

// One writer (MonitoringWorker). Readers only see an immutable, committed sample.
public sealed class ActiveProcessTracker
{
    public volatile FocusStatus Status = new();
    internal long Timestamp;
    internal Dictionary<Guid, long> Remainders = new();

    public void Reset()
    {
        Status = new();
        Remainders.Clear();
    }
}
