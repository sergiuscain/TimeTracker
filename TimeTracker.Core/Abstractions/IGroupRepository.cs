using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Abstractions;

public interface IGroupRepository
{
    Task<IReadOnlyList<Group>> GetAllAsync(CancellationToken ct = default);
    Task<Group?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Группы вместе с их задачами, по которым есть совпадение с процессами.</summary>
    Task<IReadOnlyList<Group>> GetByProcessNamesAsync(
        IReadOnlyCollection<string> processNames, CancellationToken ct = default);

    Task<DiscoveredApplication?> FindApplicationAsync(string processName, CancellationToken ct = default);
    void AddApplication(DiscoveredApplication application);

    Task AddAsync(Group group, CancellationToken ct = default);
    void Update(Group group);
    Task SaveChangesAsync(CancellationToken ct = default);
}