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
using TimeTracker.Infrastructure.ProcessWatcher;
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
var address = new BrowserUrlReading(BrowserUrlSource.AddressBar, [1], "https://example.test/");
var youtube = new BrowserUrlReading(BrowserUrlSource.Document, [2], "https://www.youtube.com/watch?v=video");
var emptyWrapper = address with { ElementId = [10], Url = "" };
var searchWrapper = address with { ElementId = [11], Url = "Search or type a URL" };
foreach (var readings in new[] { new[] { emptyWrapper, address, searchWrapper }, new[] { searchWrapper, address, emptyWrapper } })
{
    Check(BrowserWebsiteProbe.ReadHost(
        () => BrowserWebsiteProbe.SelectAddressBar(readings.Select(reading => (reading, false))),
        () => throw new Exception()) == "example.test", "valid address bar wins over blank and search wrappers");
}
Check(BrowserWebsiteProbe.ReadHost(
    () => BrowserWebsiteProbe.SelectAddressBar([(address, false), (searchWrapper, true)]),
    () => throw new Exception()) == null, "focused address control blocks website attribution");
Check(BrowserWebsiteProbe.ReadHost(
    () => BrowserWebsiteProbe.SelectAddressBar([(address, false), (searchWrapper with { Url = "https://other.test/" }, false)]),
    () => throw new Exception()) == null, "conflicting web URLs block document fallback");
Check(BrowserWebsiteProbe.ReadHost(
    () => BrowserWebsiteProbe.SelectAddressBar([(emptyWrapper, false), (searchWrapper, false)]),
    () => throw new Exception()) == null, "unreadable visible address controls block document fallback");

var control = new BrowserNode();
var tab = new BrowserNode(IsDocument: true, AutomationId: "RootWebArea", Reading: youtube);
var frame = tab with { Reading = youtube with { Url = "https://embedded.test/" } };
var tabView = new BrowserNode(ClassName: "ContentsWebView", IsDocument: true);
var pane = new BrowserNode(ClassName: "ContentsContainerView");
var allPanes = new BrowserNode(ClassName: "MultiContentsView");
var window = new BrowserNode(IsWindow: true);
BrowserUrlReading? FromFocusPath(params BrowserNode[] path) =>
    BrowserWebsiteProbe.SelectTabDocument(path,
        node => node.IsWindow ? BrowserDocumentNode.Window : BrowserWebsiteProbe.ClassifyChromiumNode(
            node.Framework, node.IsDocument, node.AutomationId, node.ClassName),
        node => node.VisiblePanes == 1)?.Reading;

Check(FromFocusPath(control, frame, control, tab, tabView, pane, allPanes, window) == youtube,
    "focus in an iframe resolves to the outer tab document through its native Document wrapper");
Check(FromFocusPath(control, frame, window) == null, "detached iframe supplies no website");
Check(FromFocusPath(tab, control, pane, allPanes, window) == null,
    "a browser panel in the tab container supplies no website");
Check(FromFocusPath(tab with { Framework = "other" }, tabView, pane, allPanes, window) == null,
    "an unknown provider's Document value supplies no website");
Check(FromFocusPath(tab, tabView, pane, allPanes with { VisiblePanes = 2 }, window) == null,
    "split tab panes leave the selected tab unconfirmed");
Check(FromFocusPath(tab, tabView, pane, allPanes) == null,
    "focus path must reach the foreground window");
Check(FromFocusPath(frame, tabView, pane, allPanes, tab, control, window) == null,
    "a tab-shaped subtree within a website cannot establish document provenance");
var browserStart = clock.GetUtcNow().UtcDateTime;
var fullscreen = BrowserWebsiteProbe.ReadProcess("browser", browserStart,
    () => BrowserWebsiteProbe.ReadHost(
        () => BrowserWebsiteProbe.SelectAddressBar([]),
        () => FromFocusPath(control, tab, tabView, pane, allPanes, window)), () => true).Single();
Check(fullscreen.ProcessName == "website:www.youtube.com" && fullscreen.Browser == "browser",
    "fullscreen document maps to website and browser");
foreach (var (changed, scenario) in new (BrowserUrlReading?, string)[]
{
    (youtube with { ElementId = [3] }, "document replaced during same-window tab switch"),
    (youtube with { Url = "https://www.youtube.com/watch?v=other" }, "same-host navigation during sample"),
    (youtube with { Url = "https://new-tab.test/" }, "cross-host navigation during sample"),
    (null, "document disappears during sample")
})
{
    int reads = 0;
    Check(BrowserWebsiteProbe.ReadHost(() => null, () => reads++ == 0 ? youtube : changed) == null, scenario);
}
Check(BrowserWebsiteProbe.ReadHost(() => null, () => youtube with { Url = "about:blank" }) == null,
    "non-web document has no website");
Check(BrowserWebsiteProbe.ReadHost(() => null, () => null) == null,
    "missing document never reuses a previous URL");
int addressReads = 0;
Check(BrowserWebsiteProbe.ReadHost(
    () => addressReads++ == 0 ? null : address with { Url = null },
    () => youtube) == null, "newly appearing address control blocks stale document selection");
Check(BrowserWebsiteProbe.ReadProcess("browser", browserStart, () => null, () => true)
    .Single().ProcessName == "browser", "missing website preserves browser fallback");
bool foreground = true;
Check(BrowserWebsiteProbe.ReadProcess("browser", browserStart, () =>
{
    foreground = false;
    return "www.youtube.com";
}, () => foreground).Count == 0, "window change during URL read discards sample");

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
Check(tracker.Status.Resource == "chrome" && !db.Sessions.Any(s => s.ProcessName.Contains("other.test")), "anonymous fallback");
settings.CurrentValue.BrowserFallback = false;
await Tick(1000);
Check(tracker.Status.Resource == null, "unmatched site");
settings.CurrentValue.MinActiveSessionDurationSeconds = 10;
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
db.Dispose();
folder.Delete(true);

sealed record BrowserNode(string ClassName = "", string Framework = "Chrome", bool IsDocument = false,
    string? AutomationId = null, bool IsWindow = false, BrowserUrlReading? Reading = null, int VisiblePanes = 1);

sealed class Clock : TimeProvider
{
    private long ticks;
    private readonly DateTime start = new DateTime(2026, 12, 12, 23, 59, 55, DateTimeKind.Local).ToUniversalTime();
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
