using Microsoft.AspNetCore.Mvc;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/sessions")]
public class SessionsController : ControllerBase
{
    private readonly ISessionService _sessions;
    private readonly ISessionRepository _repo;

    public SessionsController(ISessionService sessions, ISessionRepository repo)
    {
        _sessions = sessions;
        _repo = repo;
    }

    [HttpGet("active")]
    public async Task<IActionResult> GetActive(CancellationToken ct)
    {
        return Ok(await _sessions.GetActiveSessionsAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> GetRange(
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        [FromQuery] Guid? groupId,
        CancellationToken ct)
    {
        IReadOnlyList<Session> sessions = await _repo.GetRangeAsync(from, to, groupId, ct);
        return Ok(sessions);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        Session? session = await _repo.GetByIdAsync(id, ct);
        if (session is null) return NotFound();

        _repo.Remove(session);
        await _repo.SaveChangesAsync(ct);
        return NoContent();
    }
}