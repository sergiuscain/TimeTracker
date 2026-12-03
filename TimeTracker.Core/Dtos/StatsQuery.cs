using TimeTracker.Core.Enums;

namespace TimeTracker.Core.Dtos;

public record StatsQuery(
    StatsPeriod Period,
    Guid? GroupId = null,
    DateTime? From = null,
    DateTime? To = null);