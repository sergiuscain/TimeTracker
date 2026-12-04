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
            .OrderByDescending(p => p.StartTimeUtc)
            .ThenBy(p => p.ProcessName)
            .Select(p => new { p.ProcessName, p.DisplayName, p.StartTimeUtc })
            .ToList();
        return Ok(processes);
    }

    /// <summary>
    /// Возвращает все процессы. Вызывать только при открытии модалки добавления процесса!
    /// </summary>
    [HttpGet("all")]
    public IActionResult GetAll()
    {
        return Ok(_watcher.GetAllProcesses());
    }
}