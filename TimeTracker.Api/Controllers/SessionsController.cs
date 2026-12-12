using Microsoft.AspNetCore.Mvc;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/sessions")]
public class SessionsController : ControllerBase
{
    private readonly ISessionService _sessions;

    public SessionsController(ISessionService sessions)
    {
        _sessions = sessions;
    }

    [HttpGet("status")]
    public IActionResult Status([FromServices] TimeTracker.Core.Services.ActiveProcessTracker tracker) => Ok(tracker.Status);

    [HttpGet("active")]
    public async Task<IActionResult> GetActive(CancellationToken ct)
    {
        return Ok(await _sessions.GetActiveSessionsAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> GetRange(
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        CancellationToken ct)
    {
        return Ok(await _sessions.GetSessionsAsync(from, to, ct));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        await _sessions.RemoveSessionAsync(id, ct);
        return NoContent();
    }
}