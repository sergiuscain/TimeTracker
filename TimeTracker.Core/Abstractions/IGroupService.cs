using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Abstractions;

public interface IGroupService
{
    Task<IReadOnlyList<Group>> GetAllAsync(CancellationToken ct = default);
    Task<Group> CreateAsync(string name, string color, CancellationToken ct = default);
    Task UpdateAsync(Guid id, string name, string color, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    Task<GroupTask> AddTaskAsync(Guid groupId, string processName, string displayName, CancellationToken ct = default);
    Task RemoveTaskAsync(Guid groupId, Guid taskId, CancellationToken ct = default);
}