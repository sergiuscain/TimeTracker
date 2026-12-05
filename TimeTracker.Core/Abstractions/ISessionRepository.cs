using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Abstractions;

public interface ISessionRepository
{
    /// <summary>Активные сессии (IsActive == true), по одной на группу максимум.</summary>
    Task<IReadOnlyList<Session>> GetActiveAsync(CancellationToken ct = default);

    Task<Session?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Session>> GetRangeAsync(
        DateTime fromUtc, DateTime toUtc, Guid? groupId, CancellationToken ct = default);

    Task AddAsync(Session session, CancellationToken ct = default);
    void Update(Session session);
    void Remove(Session session);
    Task DeleteAsync(Session session, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}