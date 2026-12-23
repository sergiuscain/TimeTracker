using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Abstractions;

public interface ISessionRepository
{
    Task<IReadOnlyList<Session>> GetActiveAsync(CancellationToken ct = default, bool includePending = false);
    Task<Session?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Session>> GetRangeAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task AddAsync(Session session, CancellationToken ct = default);
    void Update(Session session);
    void Remove(Session session);
    Task SaveChangesAsync(CancellationToken ct = default);
    Task DeleteAsync(Session session, CancellationToken ct = default);
}