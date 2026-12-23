using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Services;

public class GroupService : IGroupService
{
    private readonly IGroupRepository _repo;

    public GroupService(IGroupRepository repo)
    {
        _repo = repo;
    }

    public async Task<IReadOnlyList<Group>> GetAllAsync(CancellationToken ct = default)
    {
        return await _repo.GetAllAsync(ct);
    }

    public async Task<Group> CreateAsync(string name, string color, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required", nameof(name));

        Group group = new Group { Name = name.Trim(), Color = NormalizeColor(color) };
        await _repo.AddAsync(group, ct);
        await _repo.SaveChangesAsync(ct);
        return group;
    }

    public async Task UpdateAsync(Guid id, string name, string color, CancellationToken ct = default)
    {
        Group group = await _repo.GetByIdAsync(id, ct)
            ?? throw new KeyNotFoundException($"Group {id} not found");

        group.Name = name.Trim();
        group.Color = NormalizeColor(color);
        _repo.Update(group);
        await _repo.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        Group? group = await _repo.GetByIdAsync(id, ct);
        if (group is null) return;

        group.IsDeleted = true; // soft delete
        _repo.Update(group);
        await _repo.SaveChangesAsync(ct);
    }

    public async Task<GroupTask> AddTaskAsync(
        Guid groupId, string processName, string displayName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(processName))
            throw new ArgumentException("ProcessName is required", nameof(processName));

        Group group = await _repo.GetByIdAsync(groupId, ct)
            ?? throw new KeyNotFoundException($"Group {groupId} not found");

        string normalized = TrackedResource.NormalizeTaskName(processName);

        if (group.Tasks.Any(t => t.ProcessName == normalized))
            throw new InvalidOperationException($"Process '{normalized}' already in group");

        IReadOnlyList<Group> allGroups = await _repo.GetAllAsync(ct);
        Group? existingGroup = allGroups.FirstOrDefault(g =>
            g.Id != groupId &&
            g.Tasks.Any(t => t.IsEnabled && t.ProcessName == normalized));
        if (existingGroup is not null)
            throw new InvalidOperationException(
                $"Process '{normalized}' is already assigned to group '{existingGroup.Name}'");

        GroupTask task = new GroupTask
        {
            GroupId = groupId,
            ProcessName = normalized,
            DisplayName = displayName.Trim()
        };
        if (!TrackedResource.IsWebsite(normalized))
        {
            var application = await _repo.FindApplicationAsync(normalized, ct);
            if (application is null)
                _repo.AddApplication(new() { ProcessName = normalized, Decision = ApplicationDecision.Known });
            else
                application.Decision = ApplicationDecision.Known;
        }
        group.Tasks.Add(task);   // EF сам пометит как Added
        await _repo.SaveChangesAsync(ct);
        return task;
    }

    public async Task RemoveTaskAsync(Guid groupId, Guid taskId, CancellationToken ct = default)
    {
        Group group = await _repo.GetByIdAsync(groupId, ct)
            ?? throw new KeyNotFoundException($"Group {groupId} not found");

        GroupTask task = group.Tasks.FirstOrDefault(t => t.Id == taskId)
            ?? throw new KeyNotFoundException($"Task {taskId} not found");

        group.Tasks.Remove(task);
        await _repo.SaveChangesAsync(ct);
    }

    private static string NormalizeColor(string color)
    {
        if (string.IsNullOrWhiteSpace(color))
            return "#808080";

        string trimmed = color.Trim();
        return System.Text.RegularExpressions.Regex.IsMatch(trimmed, "^#[0-9A-Fa-f]{6}$")
            ? trimmed.ToLowerInvariant()
            : "#808080";
    }
}