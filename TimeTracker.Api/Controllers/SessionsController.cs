using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;
using TimeTracker.Core.Services;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/sessions")]
public class SessionsController : ControllerBase
{
    private readonly ISessionService _sessions;
    private readonly IGroupRepository _groups;

    public SessionsController(ISessionService sessions, IGroupRepository groups)
    {
        _sessions = sessions;
        _groups = groups;
    }

    [HttpGet("status")]
    public IActionResult Status([FromServices] ActiveProcessTracker tracker) => Ok(tracker.Status);

    [HttpGet("active")]
    public async Task<IActionResult> GetActive(CancellationToken ct)
    {
        return await WithGroups(await _sessions.GetActiveSessionsAsync(ct), ct);
    }

    [HttpGet]
    public async Task<IActionResult> GetRange(
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        CancellationToken ct)
    {
        return await WithGroups(await _sessions.GetSessionsAsync(from, to, ct), ct);
    }

    public sealed record AssignGroupRequest([property: JsonRequired] Guid? GroupId);

    [HttpPut("{id:guid}/group")]
    public async Task<IActionResult> AssignGroup(Guid id, AssignGroupRequest request, CancellationToken ct)
    {
        await _sessions.AssignGroupAsync(id, request.GroupId, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/end")]
    public async Task<IActionResult> End(Guid id, CancellationToken ct)
    {
        await _sessions.EndSessionAsync(id, ct);
        return NoContent();
    }

    private async Task<IActionResult> WithGroups(IReadOnlyList<Session> sessions, CancellationToken ct)
    {
        var grouping = new SessionGrouping(await _groups.GetAllAsync(ct));
        return Ok(sessions.Select(session =>
        {
            var attribution = grouping.Resolve(session);
            return new
            {
                session.Id, session.ProcessName, session.DisplayName, session.StartedAt,
                session.EndedAt, session.LastHeartbeatAt, session.AccumulatedSeconds, session.IsActive,
                session.AssignedGroupId,
                GroupId = attribution?.Group.Id,
                RuleProcessName = attribution?.Rule?.ProcessName,
                CanAssignGroup = SessionGrouping.CanAssign(session)
            };
        }).ToArray());
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        await _sessions.RemoveSessionAsync(id, ct);
        return NoContent();
    }
}