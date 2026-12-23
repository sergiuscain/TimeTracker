namespace TimeTracker.Core.Entities;

public enum ApplicationDecision { Known, Pending, Ignored }

public sealed class DiscoveredApplication
{
    public required string ProcessName { get; init; }
    public DateTime FirstSeenAt { get; init; }
    public ApplicationDecision Decision { get; set; }
}
