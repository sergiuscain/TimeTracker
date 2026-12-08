using TimeTracker.Core.Dtos;
using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Abstractions;

public interface ISessionService
{
    Task TickAsync(CancellationToken ct = default);
    Task RecoverAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Session>> GetActiveSessionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Session>> GetSessionsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task RemoveSessionAsync(Guid id, CancellationToken ct = default);
    Task<StatsResult> GetStatsAsync(StatsQuery query, CancellationToken ct = default);
}