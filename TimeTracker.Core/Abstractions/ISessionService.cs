using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Abstractions;

public interface ISessionService
{
    // Returns the process name when this tick saves a new application discovery.
    Task<string?> TickAsync(CancellationToken ct = default);
    Task RecoverAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Session>> GetActiveSessionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Session>> GetSessionsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task AssignGroupAsync(Guid id, Guid? groupId, CancellationToken ct = default);
    Task EndSessionAsync(Guid id, CancellationToken ct = default);
    Task RemoveSessionAsync(Guid id, CancellationToken ct = default);
}
