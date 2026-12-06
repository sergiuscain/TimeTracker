using TimeTracker.Core.Enums;

namespace TimeTracker.Core.Dtos;

public record StatsQuery(
    StatsPeriod Period,
    int Offset = 0,
    Guid? GroupId = null);