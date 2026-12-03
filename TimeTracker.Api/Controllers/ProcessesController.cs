using Microsoft.AspNetCore.Mvc;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/processes")]
public class ProcessesController : ControllerBase
{
    private readonly IProcessWatcher _watcher;

    public ProcessesController(IProcessWatcher watcher)
    {
        _watcher = watcher;
    }

    [HttpGet("running")]
    public IActionResult GetRunning()
    {
        var processes = _watcher.GetRunningProcesses()
            .Select(p => new { p.ProcessName, p.StartTimeUtc })
            .OrderBy(p => p.ProcessName)
            .ToList();
        return Ok(processes);
    }
}