using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TimeTracker.Api;
using TimeTracker.Api.Controllers;
using TimeTracker.Core.Entities;
using TimeTracker.Core.Enums;
using TimeTracker.Core.Services;
using TimeTracker.Infrastructure.Persistence;
using TimeTracker.Infrastructure.Repositories;

internal static class DiscoveryChecks
{
    internal static async Task RunAsync(string folder, Action<bool, string> check)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={Path.Combine(folder, "discovery.db")};Pooling=False").Options;

        using var db = new AppDbContext(options);
        await db.Database.MigrateAsync("20261208091636_InitialCreate");
        var games = new Group { Name = "Игры" };
        var archived = new Group
        {
            Name = "Архив",
            IsDeleted = true,
            Tasks =
            [
                new() { ProcessName = "archiveapp", IsEnabled = false },
                new() { ProcessName = "\u00a0ÉDITEUR\t", IsEnabled = false },
                new() { ProcessName = "\tWEBSITE:archive.test\u00a0" },
                new() { ProcessName = "игра", IsEnabled = false },
            ]
        };
        db.Groups.AddRange(games, archived);
        await db.SaveChangesAsync();
        var now = DateTime.UtcNow;
        foreach (var name in new[] { "historyapp", "\u2003ИГРА\t" })
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Sessions (Id, ProcessName, StartedAt, EndedAt, LastHeartbeatAt, AccumulatedSeconds, IsActive)
                VALUES ({Guid.NewGuid()}, {name}, {now}, {now}, {now}, {0}, {false})
                """);
        await db.Database.MigrateAsync();
        check(!db.Database.HasPendingModelChanges(), "discovery migration matches EF model");
        check((await db.DiscoveredApplications.OrderBy(a => a.ProcessName).Select(a => a.ProcessName)
            .ToListAsync()).SequenceEqual(new[] { "archiveapp", "historyapp", "éditeur", "игра" }),
            "migration deduplicates Unicode history and hidden rules using tracker normalization");

        var clock = new Clock();
        clock.Advance(6000); // Keep the discovery checks on one local day.
        var watcher = new Watcher();
        var settings = new Settings();
        settings.CurrentValue.MinActiveSessionDurationSeconds = 10;
        var tracker = new ActiveProcessTracker();
        var discoveries = new List<string>();
        async Task Tick(string name, int ms = 1000, string? browser = null, bool recover = false)
        {
            clock.Advance(ms);
            watcher.Process = new(name, "private window title", clock.GetUtcNow().UtcDateTime, browser);
            using var scope = new AppDbContext(options);
            var service = new SessionService(watcher, new GroupRepository(scope), new SessionRepository(scope), clock, settings, tracker);
            if (recover) await service.RecoverAsync();
            else if (await service.TickAsync() is { } discovered) discoveries.Add(discovered);
        }

        await Tick("archiveapp");
        await Tick("historyapp");
        await Tick("Игра");
        await Tick("Éditeur");
        await Tick("website:new.test");
        await Tick("website:new.test", browser: "firefox");
        await Tick("chrome", browser: "chrome");
        await Tick("timetracker");
        check(!await db.DiscoveredApplications.AnyAsync(a => a.Decision == ApplicationDecision.Pending),
            "legacy applications, websites, recognized browsers and TimeTracker do not produce prompts");
        check(discoveries.Count == 0, "only new applications produce discovery events");

        await Tick("NewGame");
        for (int i = 0; i < 10; i++) await Tick("newgame");
        await Tick("newgame", 60000); // The prior 10 seconds are kept; the gap adds nothing.
        await Tick("newgame");
        await Tick("newgame", recover: true);
        await Tick("newgame");
        check(discoveries.SequenceEqual(new[] { "newgame" }), "first discovery emits once across repeated ticks and recovery");
        check(await db.DiscoveredApplications.CountAsync(app => app.Decision == ApplicationDecision.Pending) == 1
            && await db.Sessions.Where(s => s.ProcessName == "newgame").SumAsync(s => s.AccumulatedSeconds) == 10,
            "one case-insensitive prompt survives recovery, preserving confirmed time and the minimum duration");
        var sessionRepo = new SessionRepository(db);
        var groupRepo = new GroupRepository(db);
        var groupService = new GroupService(groupRepo);
        var apps = new ApplicationsController(db, groupService);
        var pending = (OkObjectResult)await apps.Pending(default);
        check(JsonSerializer.SerializeToElement(pending.Value).GetArrayLength() == 1
            && !(await sessionRepo.GetRangeAsync(DateTime.MinValue, DateTime.MaxValue)).Any(s => s.ProcessName == "newgame"),
            "pending application is listed once and its sessions are hidden");
        check(await apps.Decide(new("newgame", archived.Id), default) is NotFoundObjectResult
            && await apps.Decide(new("website:new.test", null), default) is BadRequestObjectResult,
            "hidden groups and websites cannot be submitted as decisions");
        check(await apps.Decide(new("newgame", games.Id), default) is NoContentResult,
            "new game assigned after its process closes");
        var stats = await new StatsService(sessionRepo, groupRepo).GetStatsAsync(new(StatsPeriod.All));
        check(stats.Groups.Single(g => g.GroupId == games.Id).TotalSeconds == 10
            && await apps.Decide(new("newgame", games.Id), default) is NotFoundObjectResult,
            "assignment publishes buffered time exactly once");
        var gameRule = await db.GroupTasks.SingleAsync(task => task.ProcessName == "newgame");
        await groupService.RemoveTaskAsync(games.Id, gameRule.Id);
        await Tick("newgame");
        check(tracker.Status.Resource is null, "removing a rule does not rediscover a known application");

        await Tick("skipgame");
        for (int i = 0; i < 10; i++) await Tick("skipgame");
        check(!(await sessionRepo.GetActiveAsync()).Any(s => s.ProcessName == "skipgame"),
            "active API hides buffered time");
        check(await apps.Decide(new("skipgame", null), default) is NoContentResult
            && !await db.Sessions.AnyAsync(s => s.ProcessName == "skipgame"), "ignore removes buffered time");
        await Tick("skipgame", recover: true);
        await Tick("skipgame");
        check(tracker.Status.Resource is null && !await db.Sessions.AnyAsync(s => s.ProcessName == "skipgame"),
            "ignored application does not reappear after recovery");

        await Tick("latergame");
        for (int i = 0; i < 10; i++) await Tick("latergame");
        bool downgradeBlocked = false;
        try
        {
            await db.Database.MigrateAsync("20261208091636_InitialCreate");
        }
        catch (SqliteException e) when (e.Message.Contains("Resolve pending applications before downgrading TimeTracker"))
        {
            downgradeBlocked = true;
        }
        check(downgradeBlocked
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "latergame" && app.Decision == ApplicationDecision.Pending)
            && await db.Sessions.AnyAsync(s => s.ProcessName == "latergame" && s.AccumulatedSeconds == 10),
            "downgrade reports pending decisions and preserves unresolved time");
        // EF may already have rolled back newer migrations before the discovery downgrade is refused.
        await db.Database.MigrateAsync();

        var backups = new BackupsController(db, tracker);
        var backupId = JsonSerializer.SerializeToElement(((OkObjectResult)backups.Create(new())).Value).GetProperty("id").GetGuid();
        var digest = JsonSerializer.SerializeToElement(((OkObjectResult)backups.Preview(backupId)).Value).GetProperty("digest").GetString()!;
        var backupsFolder = Path.Combine(Path.GetDirectoryName(ConfigHelper.GetConfigPath())!, "Backups");
        async Task<(Guid Id, string Digest)> WriteLegacySnapshot(JsonObject payload)
        {
            payload["Settings"]!.AsObject().Remove("JournalUntrackedDomains");
            foreach (var session in payload["Sessions"]!.AsArray())
            {
                session!.AsObject().Remove("AssignedGroupId");
                session.AsObject().Remove("BrowserFallbackProcessName");
            }
            var id = Guid.NewGuid();
            var checksum = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload)));
            await File.WriteAllBytesAsync(Path.Combine(backupsFolder, id + ".json"),
                JsonSerializer.SerializeToUtf8Bytes(new { Sha256 = checksum, Payload = payload }));
            var preview = JsonSerializer.SerializeToElement(((OkObjectResult)backups.Preview(id)).Value);
            check(!preview.GetProperty("JournalUntrackedDomains").GetBoolean(), $"backup v{payload["Version"]} previews domain journaling as disabled");
            return (id, preview.GetProperty("digest").GetString()!);
        }
        void EnableDomainJournal()
        {
            var path = ConfigHelper.GetConfigPath();
            var config = JsonNode.Parse(File.ReadAllText(path))!;
            config["TimeTracker"]!["JournalUntrackedDomains"] = true;
            File.WriteAllText(path, config.ToJsonString());
        }
        var v2Data = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(backupsFolder, backupId + ".json")))!
            ["Payload"]!.AsObject();
        v2Data["Version"] = 2;
        var v2 = await WriteLegacySnapshot(v2Data);
        await groupService.AddTaskAsync(games.Id, "latergame", "Later Game");
        check(!(await db.DiscoveredApplications.AnyAsync(app => app.Decision == ApplicationDecision.Pending)),
            "manual group assignment settles the pending prompt");
        await groupService.AddTaskAsync(games.Id, "skipgame", "Skip Game");
        await Tick("skipgame");
        check(tracker.Status.GroupId == games.Id && tracker.Status.Seconds == 0,
            "manual assignment can resume tracking without reviving discarded time");
        check(backups.Restore(new(backupId, digest, new())) is OkObjectResult
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "skipgame" && app.Decision == ApplicationDecision.Ignored)
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "latergame" && app.Decision == ApplicationDecision.Pending)
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "игра" && app.Decision == ApplicationDecision.Known)
            && await db.Sessions.AnyAsync(s => s.ProcessName == "latergame" && !s.IsActive && s.AccumulatedSeconds == 10),
            "backup from migrated data restores Unicode names, decisions and pending activity");
        await Tick("latergame");
        check(await apps.Decide(new("latergame", null), default) is NoContentResult
            && !await db.Sessions.AnyAsync(s => s.ProcessName == "latergame"), "ignoring an application clears current time");
        EnableDomainJournal();
        check(backups.Restore(new(v2.Id, v2.Digest, new())) is OkObjectResult
            && !SettingsController.Current().JournalUntrackedDomains
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "skipgame" && app.Decision == ApplicationDecision.Ignored)
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "latergame" && app.Decision == ApplicationDecision.Pending)
            && await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "игра" && app.Decision == ApplicationDecision.Known)
            && await db.Sessions.AnyAsync(s => s.ProcessName == "latergame" && s.AccumulatedSeconds == 10),
            "backup v2 restores application decisions and sessions with domain journaling disabled");

        var legacyData = new BackupsController.Snapshot(1, DateTime.UtcNow, [archived],
            [new() { ProcessName = "legacyapp", IsActive = false, EndedAt = DateTime.UtcNow }],
            SettingsController.Current(), new());
        var v1Data = JsonSerializer.SerializeToNode(legacyData)!.AsObject();
        v1Data.Remove("DiscoveredApplications");
        var v1 = await WriteLegacySnapshot(v1Data);
        EnableDomainJournal();
        check(backups.Restore(new(v1.Id, v1.Digest, new())) is OkObjectResult
            && !SettingsController.Current().JournalUntrackedDomains
            && await db.DiscoveredApplications.CountAsync(app => app.Decision == ApplicationDecision.Known) == 4,
            "backup v1 recognizes historical apps and disables domain journaling");
        check(discoveries.SequenceEqual(new[] { "newgame", "skipgame", "latergame" }),
            "decisions and backup restores do not emit discovery events");

        await db.Database.MigrateAsync("20261208091636_InitialCreate");
        check(await db.Sessions.AnyAsync(s => s.ProcessName == "legacyapp"),
            "downgrade succeeds after pending decisions are resolved and retains history");
        db.Database.Migrate();
        check(await db.DiscoveredApplications.AnyAsync(app => app.ProcessName == "éditeur" && app.Decision == ApplicationDecision.Known),
            "synchronous startup migration also normalizes Unicode names");
    }
}
