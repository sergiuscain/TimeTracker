using Microsoft.AspNetCore.Mvc;
using TimeTracker.Api.Contracts;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/groups")]
public class GroupsController : ControllerBase
{
    private readonly IGroupService _groups;

    public GroupsController(IGroupService groups)
    {
        _groups = groups;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        return Ok(await _groups.GetAllAsync(ct));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateGroupRequest request, CancellationToken ct)
    {
        Group group = await _groups.CreateAsync(request.Name, request.Color, ct);
        return CreatedAtAction(nameof(GetAll), new { id = group.Id }, group);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, [FromBody] UpdateGroupRequest request, CancellationToken ct)
    {
        await _groups.UpdateAsync(id, request.Name, request.Color, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _groups.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/tasks")]
    public async Task<IActionResult> AddTask(
        Guid id, [FromBody] AddTaskRequest request, CancellationToken ct)
    {
        GroupTask task = await _groups.AddTaskAsync(id, request.ProcessName, request.DisplayName, ct);
        return Created($"/api/groups/{id}/tasks/{task.Id}", task);
    }

    [HttpPut("{id:guid}/tasks/{taskId:guid}/move/{destination:guid}")]
    public async Task<IActionResult> Move(Guid id, Guid taskId, Guid destination,
        [FromServices] IGroupRepository repository, CancellationToken ct)
    {
        var groups = await repository.GetAllAsync(ct);
        var task = groups.FirstOrDefault(g => g.Id == id)?.Tasks.FirstOrDefault(t => t.Id == taskId);
        var target = groups.FirstOrDefault(g => g.Id == destination);
        if (target == null || task == null) return NotFound();
        if (target.Tasks.Any(t => t.ProcessName == task.ProcessName)) return Conflict();
        task.GroupId = destination;
        await repository.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}/tasks/{taskId:guid}")]
    public async Task<IActionResult> RemoveTask(
        Guid id, Guid taskId, CancellationToken ct)
    {
        await _groups.RemoveTaskAsync(id, taskId, ct);
        return NoContent();
    }
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        Group? group = (await _groups.GetAllAsync(ct)).FirstOrDefault(g => g.Id == id);
        return group is null ? NotFound() : Ok(group);
    }
}