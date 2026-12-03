using System.Text.Json.Serialization;

namespace TimeTracker.Core.Entities;

public class Session
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid GroupId { get; set; }

    [JsonIgnore]
    public Group? Group { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }
    public DateTime LastHeartbeatAt { get; set; } = DateTime.UtcNow;

    public long AccumulatedSeconds { get; set; }
    public bool IsActive { get; set; } = true;
}