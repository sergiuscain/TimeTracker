using Microsoft.EntityFrameworkCore;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;
using TimeTracker.Infrastructure.Persistence;

namespace TimeTracker.Infrastructure.Repositories;

public class SessionRepository : ISessionRepository
{
    private readonly AppDbContext _db;

    public SessionRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Session>> GetActiveAsync(CancellationToken ct = default)
    {
        return await _db.Sessions
            .Where(x => x.IsActive)
            .ToListAsync(ct);
    }

    public async Task<Session?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.Sessions.FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<IReadOnlyList<Session>> GetRangeAsync(
        DateTime fromUtc, DateTime toUtc, Guid? groupId, CancellationToken ct = default)
    {
        IQueryable<Session> q = _db.Sessions
            .Where(x => x.StartedAt < toUtc && (x.EndedAt == null || x.EndedAt > fromUtc));

        if (groupId.HasValue)
            q = q.Where(x => x.GroupId == groupId.Value);

        return await q
            .OrderByDescending(x => x.StartedAt)
            .ToListAsync(ct);
    }

    public async Task AddAsync(Session session, CancellationToken ct = default)
    {
        await _db.Sessions.AddAsync(session, ct);
    }

    public void Update(Session session)
    {
        _db.Sessions.Update(session);
    }

    public void Remove(Session session)
    {
        _db.Sessions.Remove(session);
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        return _db.SaveChangesAsync(ct);
    }

    public Task DeleteAsync(Session session, CancellationToken ct = default)
    {
        _db.Sessions.Remove(session);
        return Task.CompletedTask;
    }
}