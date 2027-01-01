namespace TimeTracker.Core.Entities;

public class Session
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid? AssignedGroupId { get; set; }
    public string? BrowserFallbackProcessName { get; set; }

    public string ProcessName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }
    public DateTime LastHeartbeatAt { get; set; } = DateTime.UtcNow;

    public long AccumulatedSeconds { get; set; }
    public bool IsActive { get; set; } = true;
}