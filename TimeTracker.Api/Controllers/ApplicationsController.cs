using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;
using TimeTracker.Core.Services;
using TimeTracker.Infrastructure.Persistence;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/applications")]
public sealed class ApplicationsController(AppDbContext db, IGroupService groups) : ControllerBase
{
    public sealed record DecisionRequest(string ProcessName, [property: JsonRequired] Guid? GroupId);

    [HttpGet("pending")]
    public async Task<IActionResult> Pending(CancellationToken ct) => Ok(await db.DiscoveredApplications
        .Where(app => app.Decision == ApplicationDecision.Pending)
        .OrderBy(app => app.FirstSeenAt).ThenBy(app => app.ProcessName)
        .Select(app => new { app.ProcessName })
        .ToListAsync(ct));

    [HttpPost("decision")]
    public async Task<IActionResult> Decide(DecisionRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ProcessName) || TrackedResource.IsWebsite(request.ProcessName.Trim()))
            return BadRequest(new { error = "Укажите имя приложения." });

        var name = TrackedResource.NormalizeTaskName(request.ProcessName);
        var app = await db.DiscoveredApplications.FindAsync([name], ct);
        if (app?.Decision != ApplicationDecision.Pending)
            return NotFound(new { error = "Это приложение уже обработано или больше не доступно." });

        if (request.GroupId is Guid groupId)
        {
            if (!await db.Groups.AnyAsync(group => group.Id == groupId, ct))
                return NotFound(new { error = "Группа больше не доступна. Выберите другую группу." });

            // Adding the rule also settles the prompt in the same SaveChanges.
            await groups.AddTaskAsync(groupId, name, name, ct);
        }
        else
        {
            using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Sessions.Where(session => session.ProcessName == name).ExecuteDeleteAsync(ct);
            app.Decision = ApplicationDecision.Ignored;
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }

        return NoContent();
    }
}
