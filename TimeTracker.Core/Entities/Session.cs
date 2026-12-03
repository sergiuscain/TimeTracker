namespace TimeTracker.Core.Entities;

public class Session
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }
    public Group? Group { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }          // null = сессия идёт
    public DateTime LastHeartbeatAt { get; set; } = DateTime.UtcNow;

    /// <summary>Накопленные секунды, инкрементально пишутся в БД.</summary>
    public long AccumulatedSeconds { get; set; }

    public bool IsActive { get; set; } = true;
}