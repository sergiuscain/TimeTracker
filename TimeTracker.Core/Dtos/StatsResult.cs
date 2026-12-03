namespace TimeTracker.Core.Dtos;

public record GroupStat(Guid GroupId, string Name, string Color, long TotalSeconds);

public record TimelinePoint(DateTime DateUtc, IReadOnlyDictionary<Guid, long> SecondsByGroup);

public record StatsResult(
    IReadOnlyList<GroupStat> Groups,
    IReadOnlyList<TimelinePoint> Timeline);