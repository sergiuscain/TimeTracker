using Microsoft.EntityFrameworkCore;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;
using TimeTracker.Infrastructure.Persistence;

namespace TimeTracker.Infrastructure.Repositories;

public class GroupRepository : IGroupRepository
{
    private readonly AppDbContext _db;

    public GroupRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Group>> GetAllAsync(CancellationToken ct = default)
    {
        return await _db.Groups
            .Include(x => x.Tasks)
            .OrderBy(x => x.Name)
            .ToListAsync(ct);
    }

    public async Task<Group?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.Groups
            .Include(x => x.Tasks)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task<IReadOnlyList<Group>> GetByProcessNamesAsync(
        IReadOnlyCollection<string> processNames, CancellationToken ct = default)
    {
        if (processNames.Count == 0)
            return Array.Empty<Group>();

        return await _db.Groups
            .Include(x => x.Tasks)
            .Where(g => g.Tasks.Any(t => t.IsEnabled && processNames.Contains(t.ProcessName)))
            .ToListAsync(ct);
    }

    public async Task<DiscoveredApplication?> FindApplicationAsync(string processName, CancellationToken ct = default) =>
        await _db.DiscoveredApplications.FindAsync([processName], ct);

    public void AddApplication(DiscoveredApplication application) =>
        _db.DiscoveredApplications.Add(application);

    public async Task AddAsync(Group group, CancellationToken ct = default)
    {
        await _db.Groups.AddAsync(group, ct);
    }

    public void Update(Group group)
    {
        _db.Groups.Update(group);
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        return _db.SaveChangesAsync(ct);
    }
}