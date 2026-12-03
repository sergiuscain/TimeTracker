using TimeTracker.Core.Dtos;

namespace TimeTracker.Core.Abstractions;

public interface IStatsService
{
    Task<StatsResult> GetStatsAsync(StatsQuery query, CancellationToken ct = default);
}