using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TimeTracker.Api.Contracts;
using TimeTracker.Core.Entities;
using TimeTracker.Core.Services;
using TimeTracker.Infrastructure.Persistence;

namespace TimeTracker.Api.Controllers;

[ApiController]
[Route("api/backups")]
public sealed class BackupsController(AppDbContext db, ActiveProcessTracker tracker) : ControllerBase
{
    private const int CurrentVersion = 3;

    public record Goal(string Mode, int Minutes);
    public record Snapshot(int Version, DateTime Created, List<Group> Groups, List<Session> Sessions,
        AppSettingsResponse Settings, Dictionary<Guid, Goal> Goals,
        List<DiscoveredApplication>? DiscoveredApplications = null);
    public record RestoreRequest(Guid Id, string Digest, Dictionary<Guid, Goal> CurrentGoals);
    private static string Folder => Path.Combine(Path.GetDirectoryName(ConfigHelper.GetConfigPath())!, "Backups");
    private static string Filename(Guid id) => Path.Combine(Folder, $"{id:D}.json");
    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static bool Valid(Snapshot data) => data is { Version: 1 or 2 or CurrentVersion, Groups: not null, Sessions: not null, Goals: not null, Settings: not null }
        && data.Created != default && data.Groups.All(g => g != null && g.Id != Guid.Empty && !string.IsNullOrWhiteSpace(g.Name)
            && g.Color != null && g.Tasks != null && g.Tasks.All(t => t != null && t.GroupId == g.Id && t.Id != Guid.Empty
                && !string.IsNullOrWhiteSpace(t.ProcessName) && t.DisplayName != null))
        && data.Sessions.All(s => s != null && s.Id != Guid.Empty && s.StartedAt != default && s.AccumulatedSeconds >= 0
            && !string.IsNullOrWhiteSpace(s.ProcessName) && s.LastHeartbeatAt >= s.StartedAt && s.IsActive == (s.EndedAt == null)
            && (s.AssignedGroupId == null || SessionGrouping.CanAssign(s) && data.Groups.Any(g => g.Id == s.AssignedGroupId))
            && (s.BrowserFallbackProcessName == null || TrackedResource.IsWebsite(s.ProcessName)
                && TrackedResource.IsKnownBrowser(s.BrowserFallbackProcessName)))
        && (data.Version == 1 || data.DiscoveredApplications is not null
            && data.DiscoveredApplications.All(app => app != null && !string.IsNullOrWhiteSpace(app.ProcessName)
                && !TrackedResource.IsWebsite(app.ProcessName)
                && app.ProcessName == TrackedResource.NormalizeTaskName(app.ProcessName)
                && Enum.IsDefined(app.Decision))
            && data.DiscoveredApplications.Select(app => app.ProcessName).Distinct().Count() == data.DiscoveredApplications.Count)
        && data.Goals.Values.All(g => g is { Mode: "minimum" or "maximum", Minutes: > 0 and <= 10080 })
        && data.Settings is { GracePeriodSeconds: >= 0 and <= 3600, MinActiveSessionDurationSeconds: >= 0 and <= 3600,
            Theme: null or "classic" or "slate" or "graphite" or "aurora" or "amethyst" or "cloud" or "sand", CloseBehavior: null or "exit" or "minimizeToTray" };

    private static (Snapshot Data, string Hash) Read(Guid id)
    {
        var bytes = System.IO.File.ReadAllBytes(Filename(id));
        using var envelope = JsonDocument.Parse(bytes);
        var root = envelope.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("Payload", out var payload) ||
            !root.TryGetProperty("Sha256", out var checksum) || checksum.ValueKind != JsonValueKind.String ||
            checksum.GetString() != Digest(System.Text.Encoding.UTF8.GetBytes(payload.GetRawText())))
            throw new InvalidDataException();
        var data = payload.Deserialize<Snapshot>() ?? throw new InvalidDataException();
        if (!Valid(data)) throw new InvalidDataException();
        if (data.Version is 1 or 2)
            data = data with { Settings = data.Settings with { JournalUntrackedDomains = false } };
        return (data, Digest(bytes));
    }

    private Guid Save(Dictionary<Guid, Goal> goals)
    {
        var data = new Snapshot(CurrentVersion, DateTime.UtcNow,
            db.Groups.IgnoreQueryFilters().AsNoTracking().Include(g => g.Tasks).ToList(),
            db.Sessions.AsNoTracking().ToList(), SettingsController.Current(), goals,
            db.DiscoveredApplications.AsNoTracking().ToList());
        if (!Valid(data)) throw new InvalidDataException("Проверьте данные, настройки и цели.");
        Directory.CreateDirectory(Folder);
        var id = Guid.NewGuid();
        var path = Filename(id);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { Sha256 = Digest(JsonSerializer.SerializeToUtf8Bytes(data)), Payload = data });
        System.IO.File.WriteAllBytes(path + ".tmp", bytes);
        System.IO.File.Move(path + ".tmp", path);
        if (Read(id).Hash != Digest(bytes)) throw new IOException("Ошибка проверки копии.");
        return id;
    }

    [HttpPost]
    public IActionResult Create([FromBody] Dictionary<Guid, Goal> goals)
    {
        using var tx = db.Database.BeginTransaction();
        var id = Save(goals);
        tx.Commit();
        return Ok(new { id });
    }

    [HttpGet]
    public IActionResult List() => Ok(Directory.Exists(Folder)
        ? new DirectoryInfo(Folder).EnumerateFiles("*.json").OrderByDescending(f => f.LastWriteTimeUtc)
            .Where(f => Guid.TryParseExact(Path.GetFileNameWithoutExtension(f.Name), "D", out _))
            .Select(f => new { id = Path.GetFileNameWithoutExtension(f.Name), date = f.LastWriteTimeUtc }).ToArray()
        : []);

    [HttpGet("{id:guid}")]
    public IActionResult Preview(Guid id)
    {
        try
        {
            var (data, hash) = Read(id);
            return Ok(new { id, digest = hash, data.Created, count = data.Sessions.Count,
                first = data.Sessions.Min(s => (DateTime?)s.StartedAt), last = data.Sessions.Max(s => (DateTime?)s.LastHeartbeatAt),
                groups = data.Groups.Count(g => !g.IsDeleted), goals = data.Goals.Count, data.Settings.BrowserFallback,
                data.Settings.JournalUntrackedDomains });
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException)
        {
            return BadRequest(new { error = "Копия недоступна, повреждена или несовместима." });
        }
    }

    private static IEnumerable<DiscoveredApplication> KnownApplications(Snapshot data) =>
        data.Groups.SelectMany(group => group.Tasks.Select(task => task.ProcessName))
            .Concat(data.Sessions.Select(session => session.ProcessName))
            .Select(name => name.Trim())
            .Where(name => !TrackedResource.IsWebsite(name))
            .Select(TrackedResource.NormalizeTaskName)
            .Distinct()
            .Select(name => new DiscoveredApplication { ProcessName = name, Decision = ApplicationDecision.Known });

    [HttpPost("restore")]
    public IActionResult Restore(RestoreRequest request)
    {
        var (data, digest) = Read(request.Id);
        if (digest != request.Digest) return Conflict(new { error = "Копия изменилась. Проверьте её ещё раз." });
        using var tx = db.Database.BeginTransaction();
        var rollback = Save(request.CurrentGoals);
        db.Sessions.ExecuteDelete();
        db.DiscoveredApplications.ExecuteDelete();
        db.GroupTasks.IgnoreQueryFilters().ExecuteDelete();
        db.Groups.IgnoreQueryFilters().ExecuteDelete();
        // Bulk deletes bypass EF's identity map.
        db.ChangeTracker.Clear();
        db.Groups.AddRange(data.Groups);
        db.DiscoveredApplications.AddRange(data.Version == 1 ? KnownApplications(data) : data.DiscoveredApplications!);
        foreach (var row in data.Sessions)
        {
            if (row.IsActive && row.AssignedGroupId == null && row.AccumulatedSeconds < data.Settings.MinActiveSessionDurationSeconds) continue;
            row.EndedAt ??= row.LastHeartbeatAt;
            row.IsActive = false;
            db.Sessions.Add(row);
        }
        db.SaveChanges();
        // Never follow a path or change OS startup registration supplied by a backup.
        var config = ConfigHelper.GetConfigPath();
        var original = System.IO.File.ReadAllBytes(config);
        var json = System.Text.Json.Nodes.JsonNode.Parse(original)!.AsObject();
        var options = json["TimeTracker"] ??= new System.Text.Json.Nodes.JsonObject();
        options["GracePeriodSeconds"] = data.Settings.GracePeriodSeconds;
        options["MinActiveSessionDurationSeconds"] = data.Settings.MinActiveSessionDurationSeconds;
        options["BrowserFallback"] = data.Settings.BrowserFallback;
        options["JournalUntrackedDomains"] = data.Settings.JournalUntrackedDomains;
        json["Application"]!["Theme"] = data.Settings.Theme;
        json["Application"]!["CloseBehavior"] = data.Settings.CloseBehavior;
        void Replace(byte[] bytes)
        {
            var temp = config + "." + Guid.NewGuid() + ".tmp";
            System.IO.File.WriteAllBytes(temp, bytes);
            System.IO.File.Move(temp, config, true);
        }
        Replace(JsonSerializer.SerializeToUtf8Bytes(json));
        try { tx.Commit(); }
        catch { Replace(original); throw; }
        tracker.Reset();
        return Ok(new { rollback, data.Goals });
    }
}
