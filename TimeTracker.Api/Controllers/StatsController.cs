using Microsoft.AspNetCore.Mvc;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Dtos;
using TimeTracker.Core.Enums;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/stats")]
public class StatsController : ControllerBase
{
    private readonly IStatsService _stats;

    public StatsController(IStatsService stats)
    {
        _stats = stats;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] StatsPeriod period = StatsPeriod.Day,
        [FromQuery] Guid? groupId = null,
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        CancellationToken ct = default)
    {
        StatsQuery query = new StatsQuery(period, groupId, from, to);
        return Ok(await _stats.GetStatsAsync(query, ct));
    }
}