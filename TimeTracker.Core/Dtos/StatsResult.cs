namespace TimeTracker.Core.Dtos;

public record GroupStat(
    Guid GroupId,
    string Name,
    string Color,
    long TotalSeconds,
    IReadOnlyDictionary<string, long> Apps);

public record TimelinePoint(DateTime Date, IReadOnlyDictionary<Guid, long> SecondsByGroup);

public record StatsResult(
    IReadOnlyList<GroupStat> Groups,
    IReadOnlyList<TimelinePoint> Timeline,
    IReadOnlyDictionary<string, string> ProcessDisplayNames, DateOnly From,
    IReadOnlyDictionary<Guid, long> SecondsByRule);