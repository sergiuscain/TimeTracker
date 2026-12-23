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

    // Pending sessions become visible as soon as the application is assigned.
    private IQueryable<Session> VisibleSessions => _db.Sessions.Where(session =>
        !_db.DiscoveredApplications.Any(app =>
            app.ProcessName == session.ProcessName && app.Decision == ApplicationDecision.Pending));

    public async Task<IReadOnlyList<Session>> GetActiveAsync(CancellationToken ct = default, bool includePending = false)
    {
        return await (includePending ? _db.Sessions : VisibleSessions)
            .Where(x => x.IsActive)
            .ToListAsync(ct);
    }

    public async Task<Session?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await VisibleSessions.FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<IReadOnlyList<Session>> GetRangeAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        return await VisibleSessions
            .Where(x => x.StartedAt < toUtc && (x.EndedAt == null || x.EndedAt > fromUtc))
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