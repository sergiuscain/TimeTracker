using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using TimeTracker.Api;
using TimeTracker.Api.Controllers;
using TimeTracker.Core.Entities;
using TimeTracker.Core.Enums;
using TimeTracker.Core.Services;
using TimeTracker.Infrastructure.Persistence;
using TimeTracker.Infrastructure.Repositories;

internal static class SessionAssignmentChecks
{
    internal static async Task RunAsync(string folder, Action<bool, string> check)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={Path.Combine(folder, "assignment.db")};Pooling=False").Options;
        using var db = new AppDbContext(options);
        await db.Database.MigrateAsync("20261223090000_DiscoveredApplications");
        var rules = new Group { Name = "Браузер", Tasks =
            [new() { ProcessName = "chrome" }, new() { ProcessName = "website:example.test" }] };
        var reading = new Group { Name = "Чтение" };
        db.Groups.AddRange(rules, reading);
        var now = DateTime.UtcNow.AddMinutes(-1);
        var legacyId = Guid.NewGuid();
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Sessions (Id, ProcessName, StartedAt, EndedAt, LastHeartbeatAt, AccumulatedSeconds, IsActive)
            VALUES ({legacyId}, {"website:example.test"}, {now}, {now.AddSeconds(3)}, {now.AddSeconds(3)}, {3}, {false})
            """);
        await db.Database.MigrateAsync();
        var legacy = await db.Sessions.AsNoTracking().SingleAsync();
        check(legacy.Id == legacyId && legacy.AccumulatedSeconds == 3 && legacy.AssignedGroupId == null
            && legacy.BrowserFallbackProcessName == null && !db.Database.HasPendingModelChanges(),
            "upgrading an existing database leaves old session data intact");

        var clock = new Clock(DateTime.Today.AddDays(-1).AddHours(12).ToUniversalTime());
        var tracker = new ActiveProcessTracker();
        var watcher = new Watcher();
        var settings = new Settings();
        settings.CurrentValue.MinActiveSessionDurationSeconds = 10;
        settings.CurrentValue.BrowserFallback = true;
        SessionService Service(AppDbContext scope) =>
            new(watcher, new GroupRepository(scope), new SessionRepository(scope), clock, settings, tracker);
        async Task Tick(string name, string? browser = "chrome", bool cached = false, int ms = 1000)
        {
            clock.Advance(ms);
            watcher.Process = new(name, "private window title", clock.GetUtcNow().UtcDateTime, browser, cached);
            using var scope = new AppDbContext(options);
            await Service(scope).TickAsync();
        }
        async Task<IActionResult> Assign(Guid sessionId, Guid? groupId)
        {
            using var scope = new AppDbContext(options);
            return await new SessionsController(Service(scope), new GroupRepository(scope))
                .AssignGroup(sessionId, new(groupId), default);
        }
        async Task<IActionResult> End(Guid sessionId)
        {
            using var scope = new AppDbContext(options);
            return await new SessionsController(Service(scope), new GroupRepository(scope)).End(sessionId, default);
        }
        Task<Session> Row(Guid id) => db.Sessions.AsNoTracking().SingleAsync(row => row.Id == id);
        var sessionRepo = new SessionRepository(db);
        var groupRepo = new GroupRepository(db);
        var stats = new StatsService(sessionRepo, groupRepo);
        var all = new TimeTracker.Core.Dtos.StatsQuery(StatsPeriod.All);

        settings.CurrentValue.JournalUntrackedDomains = true;
        await Tick("website:unknown.test", cached: true);
        check(tracker.Status.Resource == "chrome" && !await db.Sessions.AnyAsync(row => row.ProcessName == "website:unknown.test"),
            "a cached unruled address can only produce anonymous browser fallback");
        await Tick("website:https://unknown.test/read?private=1");
        await Tick("website:unknown.test");
        var unknownId = tracker.Status.SessionId!.Value;
        var unknown = await Row(unknownId);
        check(unknown.ProcessName == "website:unknown.test" && unknown.DisplayName == "unknown.test"
            && unknown.AccumulatedSeconds == 1 && tracker.Status.GroupId == rules.Id,
            "direct observation creates one domain-only session and applies browser fallback");
        check(await Assign(unknownId, reading.Id) is NoContentResult && tracker.Status.GroupId == reading.Id,
            "active one-off assignment updates committed focus");
        var assignedStats = await stats.GetStatsAsync(all);
        check(assignedStats.Groups.Single(g => g.GroupId == reading.Id).TotalSeconds == 1
            && assignedStats.Groups.Single(g => g.GroupId == rules.Id).TotalSeconds == 3
            && assignedStats.SecondsByRule.Values.Sum() == 3
            && !await db.GroupTasks.AnyAsync(t => t.GroupId == reading.Id),
            "assignment attributes a session exactly once and creates no rule or rule-move seconds");
        var sessionsController = new SessionsController(Service(db), groupRepo);
        var response = (OkObjectResult)await sessionsController.GetRange(DateTime.MinValue, DateTime.MaxValue, default);
        var journal = JsonSerializer.SerializeToElement(response.Value).EnumerateArray()
            .Single(row => row.GetProperty("Id").GetGuid() == unknownId);
        check(journal.GetProperty("GroupId").GetGuid() == reading.Id
            && journal.GetProperty("RuleProcessName").ValueKind == JsonValueKind.Null,
            "session journal uses the same attribution as statistics");

        await Tick("website:example.test");
        var secondId = tracker.Status.SessionId!.Value;
        await Tick("timetracker", browser: null);
        check(tracker.Status.SessionId == null && (await Row(unknownId)).IsActive && (await Row(secondId)).IsActive,
            "switching sites and opening the tracker keeps their grace periods separate");
        var priorHeartbeat = (await Row(unknownId)).LastHeartbeatAt;
        check(await End(unknownId) is NoContentResult && await End(unknownId) is NoContentResult,
            "manual end is safe to retry");
        var ended = await Row(unknownId);
        check(!ended.IsActive && ended.EndedAt == priorHeartbeat && ended.AccumulatedSeconds == 1
            && ended.AssignedGroupId == reading.Id && (await Row(secondId)).IsActive,
            "manual end saves the exact short row at its heartbeat without closing another context");
        await Tick("website:unknown.test");
        var freshId = tracker.Status.SessionId!.Value;
        check(freshId != unknownId && tracker.Status.Seconds == 0 && (await Row(freshId)).AssignedGroupId == null,
            "returning to the same domain starts a zero-second row without inheriting the assignment");
        await Tick("website:unknown.test");
        check(await Assign(freshId, reading.Id) is NoContentResult
            && await Assign(freshId, null) is NoContentResult && tracker.Status.GroupId == rules.Id,
            "clearing an assignment returns the session to its browser rule");
        var total = await stats.GetStatsAsync(all);
        check(total.Groups.Sum(group => group.TotalSeconds) == 5 && total.SecondsByRule[rules.Tasks[0].Id] == 1,
            "only observed time is counted and fallback time belongs to the browser rule");

        await Tick("website:example.test", browser: "firefox", cached: true);
        check(tracker.Status.SessionId == secondId && (await Row(secondId)).BrowserFallbackProcessName == null,
            "returning to a ruled site in another browser preserves its short row within grace");
        settings.CurrentValue.BrowserFallback = false;
        settings.CurrentValue.JournalUntrackedDomains = false;
        await Tick("website:example.test", browser: "msedge");
        check(tracker.Status.SessionId == secondId && tracker.Status.Seconds == 1 && tracker.Status.GroupId == rules.Id,
            "turning off fallback and domain journaling keeps accruing time in the same ruled session");

        settings.CurrentValue.JournalUntrackedDomains = true;
        await Tick("website:unruled.test");
        await Tick("website:unruled.test");
        var unruledId = tracker.Status.SessionId!.Value;
        check(tracker.Status.GroupId == null && (await Row(unruledId)).AccumulatedSeconds == 1,
            "unruled domains are actionable even with browser fallback disabled");
        check(await Assign(unruledId, reading.Id) is NoContentResult, "unruled session can be assigned without fallback");
        settings.CurrentValue.JournalUntrackedDomains = false;
        await Tick("website:unruled.test");
        check(tracker.Status.SessionId == null && (await Row(unruledId)).AccumulatedSeconds == 1,
            "turning off domain journaling stops accruing time even on a previously assigned unruled domain");
        using (var scope = new AppDbContext(options)) await Service(scope).RecoverAsync();
        check((await Row(unruledId)) is { IsActive: false, AccumulatedSeconds: 1 } persisted
            && persisted.AssignedGroupId == reading.Id, "startup recovery preserves assigned short time");

        settings.CurrentValue.JournalUntrackedDomains = true;
        await Tick("website:backup.test");
        var backupSessionId = tracker.Status.SessionId!.Value;
        await Assign(backupSessionId, reading.Id);
        var discovered = new DiscoveredApplication { ProcessName = "pending-backup", Decision = ApplicationDecision.Pending };
        db.DiscoveredApplications.Add(discovered);
        await db.SaveChangesAsync();
        var backups = new BackupsController(db, tracker);
        static JsonElement Json(IActionResult action) => JsonSerializer.SerializeToElement(((OkObjectResult)action).Value);
        var appSettings = SettingsController.Current();
        check(appSettings.MinActiveSessionDurationSeconds > 0, "backup test exercises a minimum above zero");
        async Task SaveDomainPreference(bool enabled)
        {
            var result = await new SettingsController().Update(new()
            {
                ConnectionString = appSettings.ConnectionString,
                GracePeriodSeconds = appSettings.GracePeriodSeconds,
                MinActiveSessionDurationSeconds = appSettings.MinActiveSessionDurationSeconds,
                LaunchAtStartup = appSettings.LaunchAtStartup,
                Theme = appSettings.Theme!,
                CloseBehavior = appSettings.CloseBehavior,
                BrowserFallback = appSettings.BrowserFallback,
                JournalUntrackedDomains = enabled
            }, default);
            check(Json(result).GetProperty("JournalUntrackedDomains").GetBoolean() == enabled
                && SettingsController.Current().JournalUntrackedDomains == enabled, $"settings persist domain journaling = {enabled}");
        }
        await SaveDomainPreference(true);
        var snapshot = Json(backups.Create(new())).GetProperty("id").GetGuid();
        var path = Path.Combine(Path.GetDirectoryName(ConfigHelper.GetConfigPath())!, "Backups", snapshot + ".json");
        using var envelope = JsonDocument.Parse(await File.ReadAllBytesAsync(path));
        var preview = Json(backups.Preview(snapshot));
        check(envelope.RootElement.GetProperty("Payload").GetProperty("Version").GetInt32() == 3
            && preview.GetProperty("JournalUntrackedDomains").GetBoolean(), "backup v3 previews the stored domain preference");
        var digest = preview.GetProperty("digest").GetString()!;
        await SaveDomainPreference(false);
        check(backups.Restore(new(snapshot, digest, new())) is OkObjectResult
            && SettingsController.Current().JournalUntrackedDomains
            && (await Row(backupSessionId)) is { IsActive: false, AccumulatedSeconds: 0 } restored
            && restored.AssignedGroupId == reading.Id
            && (await Row(unknownId)).BrowserFallbackProcessName == "chrome"
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == discovered.ProcessName
                && app.Decision == ApplicationDecision.Pending),
            "backup v3 restores domain preference, assignments, fallback metadata and existing application decisions");

        await Tick("website:fraction.test");
        await Tick("website:fraction.test", ms: 800);
        var focusedId = tracker.Status.SessionId!.Value;
        await End(focusedId);
        check(tracker.Status.SessionId == null && (await Row(focusedId)) is { IsActive: false, AccumulatedSeconds: 0 },
            "ending the currently sampled session clears focus and keeps the zero-second record");
        await Tick("website:fraction.test", ms: 300);
        await Tick("website:fraction.test", ms: 300);
        check(tracker.Status.SessionId != focusedId && tracker.Status.Seconds == 0,
            "a new session never inherits the manually ended session's fractional time");

        var firefoxRule = new GroupTask { GroupId = reading.Id, ProcessName = "firefox" };
        db.GroupTasks.Add(firefoxRule);
        await db.SaveChangesAsync();
        async Task CheckAttributionSplit(string host, string nextBrowser, bool useFallback, Guid? nextGroup)
        {
            settings.CurrentValue.BrowserFallback = true;
            await Tick(host);
            await Tick(host, ms: 1750);
            var oldId = tracker.Status.SessionId!.Value;
            var heartbeat = (await Row(oldId)).LastHeartbeatAt;
            settings.CurrentValue.BrowserFallback = useFallback;
            await Tick(host, browser: nextBrowser);
            var newId = tracker.Status.SessionId!.Value;
            var old = await db.Sessions.AsNoTracking().SingleOrDefaultAsync(row => row.Id == oldId);
            var next = await Row(newId);
            check(old is { IsActive: false, AccumulatedSeconds: 1, BrowserFallbackProcessName: "chrome" }
                && old.EndedAt == heartbeat && newId != oldId && next.IsActive
                && next.StartedAt == clock.GetUtcNow().UtcDateTime && next.AccumulatedSeconds == 0
                && next.BrowserFallbackProcessName == (useFallback ? nextBrowser : null)
                && tracker.Status.GroupId == nextGroup,
                $"{host}: changing attribution preserves the short row and starts a separate session");

            await Tick(host, browser: nextBrowser, ms: 250);
            check(tracker.Status.Seconds == 0, $"{host}: the original fraction does not transfer");
            await Tick(host, browser: nextBrowser, ms: 750);
            var grouping = new SessionGrouping(await groupRepo.GetAllAsync());
            check((await Row(newId)).AccumulatedSeconds == 1 && grouping.Resolve(old!)?.Group.Id == rules.Id
                && grouping.Resolve(await Row(newId))?.Group.Id == nextGroup,
                $"{host}: each segment keeps its own time and group attribution");
        }
        await CheckAttributionSplit("website:browser-switch.test", "firefox", true, reading.Id);
        await CheckAttributionSplit("website:fallback-switch.test", "chrome", false, null);

        await new GroupService(groupRepo).DeleteAsync(reading.Id);
        check(!await db.Groups.AnyAsync(g => g.Id == reading.Id && !g.IsDeleted)
            && new SessionGrouping(await groupRepo.GetAllAsync()).Resolve(await Row(unknownId))?.Group.Id == rules.Id,
            "deleting an assigned group preserves the session and restores its rule attribution");
        try
        {
            await Assign(unknownId, reading.Id);
            check(false, "deleted group must be rejected");
        }
        catch (KeyNotFoundException)
        {
            check((await Row(unknownId)).AssignedGroupId == reading.Id, "rejected assignment preserves the stored row");
        }
    }
}
