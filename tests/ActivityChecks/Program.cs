using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using TimeTracker.Api;
using TimeTracker.Api.Controllers;
using TimeTracker.Core;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;
using TimeTracker.Core.Services;
using TimeTracker.Infrastructure.Persistence;
using TimeTracker.Infrastructure.Repositories;

var folder = Directory.CreateTempSubdirectory("tt-check-");
Environment.SetEnvironmentVariable("APPDATA", folder.FullName);
ConfigHelper.EnsureConfigExists();
var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={folder.FullName}/test.db;Pooling=False").Options;
var clock = new Clock();
var watcher = new Watcher();
var settings = new Settings();
var tracker = new ActiveProcessTracker();
using var db = new AppDbContext(options);
db.Database.EnsureCreated();
var group = new Group { Name = "Разработка", Tasks = [new() { ProcessName = "code" }, new() { ProcessName = "website:qwen.ai" }, new() { ProcessName = "chrome" }] };
db.Groups.Add(group);
db.SaveChanges();
async Task Tick(int ms, bool recover = false)
{
    clock.Advance(ms);
    using var scope = new AppDbContext(options);
    var service = new SessionService(watcher, new GroupRepository(scope), new SessionRepository(scope), clock, settings, tracker);
    if (recover) await service.RecoverAsync(); else await service.TickAsync();
}
void Check(bool valid, string name)
{
    if (!valid) throw new Exception(name);
    Console.WriteLine($"OK: {name}");
}
var websiteCache = new BrowserWebsiteCache();
var browserStarted = DateTime.UtcNow;
Check(websiteCache.GetOrRemember(123, browserStarted, "youtube.com") == "youtube.com" &&
      websiteCache.GetOrRemember(123, browserStarted, null) == "youtube.com",
    "website retained when browser address bar is hidden");
Check(websiteCache.GetOrRemember(123, browserStarted.AddSeconds(1), null) == null,
    "website cache cleared when browser process restarts");
foreach (int ms in new[] { 0, 990, 1010, 990, 1010 }) await Tick(ms);
Check(tracker.Status.Seconds == 4, "fractional ticks");
await Tick(2000);
var midnight = clock.GetUtcNow().UtcDateTime.ToLocalTime().Date.ToUniversalTime();
Check(db.Sessions.Single(x => !x.IsActive).EndedAt == midnight && db.Sessions.Single(x => x.IsActive).StartedAt == midnight && db.Sessions.Sum(x => x.AccumulatedSeconds) == 6, "midnight split");
await Tick(3600000);
Check(tracker.Status.Seconds == 0 && db.Sessions.Count() == 3, "sleep gap");
watcher.Process = new("website:chat.qwen.ai", "chat.qwen.ai", midnight, "chrome");
settings.CurrentValue.BrowserFallback = true;
await Tick(1000);
Check(tracker.Status.Resource == "website:chat.qwen.ai", "site wins");
watcher.Process = new("website:other.test", "other.test", midnight, "chrome");
await Tick(1000);
await Tick(1000);
Check(tracker.Status.Resource == "chrome" && tracker.Status.GroupId == group.Id && tracker.Status.Seconds == 1
    && !db.Sessions.Any(s => s.ProcessName == "website:other.test"),
    "without opt-in, browser fallback counts time by process without writing the observed domain");
settings.CurrentValue.MinActiveSessionDurationSeconds = 10;
settings.CurrentValue.BrowserFallback = false;
await Tick(1000);
Check(tracker.Status.Resource == null && !db.Sessions.Any(s => s.ProcessName == "website:other.test"),
    "without opt-in or browser fallback, unruled observations create no session");
await Tick(0, true);
Check(!db.Sessions.Any(s => s.IsActive) && db.Sessions.Count() == 2, "short dangling sessions");
db.ChangeTracker.Clear();
var repo = new GroupRepository(db);
var other = new Group { Name = "Чтение" };
db.Groups.Add(other);
db.SaveChanges();
var move = new GroupsController(new GroupService(repo));
Check(await move.Move(group.Id, group.Tasks[0].Id, other.Id, repo, default) is NoContentResult, "move rule");
db.ChangeTracker.Clear();
Check(db.GroupTasks.Single(t => t.ProcessName == "code").GroupId == other.Id, "move persisted");
var boundaryStart = DateTime.Now.Date.AddDays(-1).AddHours(23).AddMinutes(59).ToUniversalTime();
var boundaryEnd = boundaryStart.AddMinutes(2);
var boundarySession = new Session
{
    ProcessName = "code",
    StartedAt = boundaryStart,
    EndedAt = boundaryEnd,
    LastHeartbeatAt = boundaryEnd,
    AccumulatedSeconds = 120,
    IsActive = false
};
db.Sessions.Add(boundarySession);
db.SaveChanges();
var statsService = new StatsService(new SessionRepository(db), repo);
var previousDayStats = await statsService.GetStatsAsync(new(TimeTracker.Core.Enums.StatsPeriod.Day, -1));
var currentDayStats = await statsService.GetStatsAsync(new(TimeTracker.Core.Enums.StatsPeriod.Day));
Check(previousDayStats.Groups.Sum(x => x.TotalSeconds) == 120 && currentDayStats.Groups.Count == 0,
    "cross-boundary session attributed to its start day");
db.Sessions.Remove(boundarySession);
db.SaveChanges();
db.ChangeTracker.Clear();
var controller = new BackupsController(db, tracker);
JsonElement Result(IActionResult action) => JsonSerializer.SerializeToElement(((OkObjectResult)action).Value);
var id = Result(controller.Create(new() { [group.Id] = new("minimum", 30) })).GetProperty("id").GetGuid();
var hash = Result(controller.Preview(id)).GetProperty("digest").GetString()!;
db.Sessions.ExecuteDelete();
Check(controller.Restore(new(id, "changed", new())) is ConflictObjectResult && !db.Sessions.Any(), "stale preview rejected");
var configPath = ConfigHelper.GetConfigPath();
File.WriteAllText(configPath, File.ReadAllText(configPath).Replace("30,", "55,"));
var restored = Result(controller.Restore(new(id, hash, new())));
Check(db.Sessions.Count() == 2 && db.GroupTasks.Count() == 3 && restored.GetProperty("Goals").GetProperty(group.Id.ToString()).GetProperty("Minutes").GetInt32() == 30, "restore relationships and goals");
Check(SettingsController.Current().GracePeriodSeconds == 30, "restore config");
var rollback = restored.GetProperty("rollback").GetGuid();
Check(Result(controller.Preview(rollback)).GetProperty("count").GetInt32() == 0, "rollback snapshot");
var file = Path.Combine(folder.FullName, "TimeTracker", "Backups", id + ".json");
File.WriteAllText(file, File.ReadAllText(file).Replace("minimum", "maximum"));
Check(controller.Preview(id) is BadRequestObjectResult, "checksum");
File.WriteAllText(file, "{");
Check(controller.Preview(id) is BadRequestObjectResult, "truncated backup");
await DiscoveryChecks.RunAsync(folder.FullName, Check);
await SessionAssignmentChecks.RunAsync(folder.FullName, Check);
db.Dispose();
folder.Delete(true);

sealed class Clock(DateTime? startedAt = null) : TimeProvider
{
    private long ticks;
    private readonly DateTime start = startedAt ?? new DateTime(2026, 12, 12, 23, 59, 55, DateTimeKind.Local).ToUniversalTime();
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => ticks;
    public override DateTimeOffset GetUtcNow() => start.AddTicks(ticks);
    public void Advance(int ms) => ticks += ms * TimeSpan.TicksPerMillisecond;
}
sealed class Watcher : IProcessWatcher
{
    public RunningProcess Process = new("code", "secret title", DateTime.UtcNow);
    public IReadOnlyCollection<RunningProcess> GetRunningProcesses() => [Process];
    public IReadOnlyCollection<RunningProcess> GetAllProcesses() => [Process];
}
sealed class Settings : IOptionsMonitor<TimeTrackerOptions>
{
    public TimeTrackerOptions CurrentValue { get; } = new() { MinActiveSessionDurationSeconds = 0 };
    public TimeTrackerOptions Get(string? name) => CurrentValue;
    public IDisposable? OnChange(Action<TimeTrackerOptions, string?> listener) => null;
}
