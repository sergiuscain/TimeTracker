using Microsoft.Extensions.Options;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Services;

public class SessionService : ISessionService
{
    private readonly IProcessWatcher _watcher;
    private readonly IGroupRepository _groups;
    private readonly ISessionRepository _sessions;
    private readonly TimeProvider _clock;
    private readonly ActiveProcessTracker _tracker;

    private readonly IOptionsMonitor<TimeTrackerOptions> _options;

    public SessionService(
        IProcessWatcher watcher,
        IGroupRepository groups,
        ISessionRepository sessions,
        TimeProvider clock,
        IOptionsMonitor<TimeTrackerOptions> options,
        ActiveProcessTracker tracker)
    {
        _watcher = watcher;
        _groups = groups;
        _sessions = sessions;
        _clock = clock;
        _tracker = tracker;

        _options = options;
    }

    private async Task Finish(Session session, CancellationToken ct, bool keep = false)
    {
        if (!keep && session.AssignedGroupId == null && session.AccumulatedSeconds < _options.CurrentValue.MinActiveSessionDurationSeconds)
            await _sessions.DeleteAsync(session, ct);
        else
        {
            session.IsActive = false;
            session.EndedAt = session.LastHeartbeatAt;
            _sessions.Update(session);
        }
    }

    public async Task<string?> TickAsync(CancellationToken ct = default)
    {
        var groups = await _groups.GetAllAsync(ct);
        var active = await _sessions.GetActiveAsync(ct, includePending: true);
        var process = _watcher.GetRunningProcesses().FirstOrDefault();
        var now = _clock.GetUtcNow().UtcDateTime;
        var stamp = _clock.GetTimestamp();
        var previous = _tracker.Status;
        var elapsed = _clock.GetElapsedTime(_tracker.Timestamp, stamp);
        var wall = now - (previous.SampledAt ?? now);
        // Missing observations (sleep, a stalled watcher, clock discontinuity) are not focus.
        bool gap = previous.SampledAt == null || elapsed.TotalSeconds is < 0 or > 5 ||
            wall <= TimeSpan.Zero || Math.Abs((wall - elapsed).TotalSeconds) > 1;
        var options = _options.CurrentValue;
        var midnight = now.ToLocalTime().Date.ToUniversalTime();
        var grouping = new SessionGrouping(groups);
        string? name = process?.ProcessName;
        string? fallback = null;
        bool hasWebsiteRule = false;
        bool journalUntrackedDomain = false;
        if (process?.Browser is string browser)
        {
            name = options.BrowserFallback ? browser : null;
            if (TrackedResource.TryGetWebsiteHost(process.ProcessName, out string host))
            {
                string website = TrackedResource.WebsitePrefix + host;
                hasWebsiteRule = grouping.Match(website) != null;
                journalUntrackedDomain = !hasWebsiteRule && options.JournalUntrackedDomains && !process.WebsiteFromCache;
                if (hasWebsiteRule || journalUntrackedDomain)
                {
                    name = website;
                    if (journalUntrackedDomain && options.BrowserFallback)
                        fallback = browser;
                }
            }
        }
        var rule = name == null ? null : grouping.Match(name);
        bool pending = false;
        string? discoveredApplication = null;
        // Discovery prompts are for applications.
        if (rule == null && process is { Browser: null } && name is not null &&
            !string.IsNullOrWhiteSpace(name) && !TrackedResource.IsWebsite(name.Trim()))
        {
            name = TrackedResource.NormalizeTaskName(name);
            if (name != "timetracker")
            {
                var app = await _groups.FindApplicationAsync(name, ct);
                if (app is null)
                    discoveredApplication = name;
                pending = app is null || app.Decision == ApplicationDecision.Pending;
            }
        }
        if (rule == null && !pending && !journalUntrackedDomain) name = null;

        var fractions = new Dictionary<Guid, long>();
        Session? current = null;
        long carry = 0;
        var start = now;
        foreach (var row in active)
        {
            bool sameResource = row.ProcessName == name;
            // A site rule gives the domain the same identity across browsers and fallback settings.
            bool selected = sameResource && (hasWebsiteRule || row.BrowserFallbackProcessName == fallback);
            bool continuous = !gap && selected && previous.SessionId == row.Id && row.LastHeartbeatAt == previous.SampledAt;
            long fraction = _tracker.Remainders.GetValueOrDefault(row.Id);
            if (continuous && row.LastHeartbeatAt < midnight)
            {
                long before = Math.Clamp((midnight - row.LastHeartbeatAt).Ticks, 0, elapsed.Ticks);
                row.AccumulatedSeconds += (fraction + before) / TimeSpan.TicksPerSecond;
                carry = (fraction + before) % TimeSpan.TicksPerSecond + elapsed.Ticks - before;
                row.LastHeartbeatAt = midnight;
                await Finish(row, ct, keep: true);
                start = midnight;
                continue;
            }
            bool attributionChanged = sameResource && !selected;
            if (gap || attributionChanged || row.StartedAt < midnight || (!continuous && (now - row.LastHeartbeatAt).TotalSeconds > options.GracePeriodSeconds))
            {
                // Splitting an unruled domain by browser attribution must preserve its recorded time.
                await Finish(row, ct, keep: attributionChanged && row.AccumulatedSeconds > 0);
                continue;
            }
            if (selected)
            {
                current = row;
                carry = fraction + (continuous ? elapsed.Ticks : 0);
            }
            else fractions[row.Id] = fraction;
        }
        if (name != null)
        {
            if (current == null)
            {
                // Release the filtered unique key before inserting the continuation.
                await _sessions.SaveChangesAsync(ct);
                current = new Session
                {
                    ProcessName = name,
                    DisplayName = TrackedResource.IsWebsite(name) ? name[TrackedResource.WebsitePrefix.Length..] : name,
                    BrowserFallbackProcessName = fallback,
                    StartedAt = start
                };
                await _sessions.AddAsync(current, ct);
            }
            current.LastHeartbeatAt = now;
            current.AccumulatedSeconds += carry / TimeSpan.TicksPerSecond;
            fractions[current.Id] = carry % TimeSpan.TicksPerSecond;
        }
        // Persist discovery with its first sample, after any intermediate save for a session split.
        if (discoveredApplication is not null)
            _groups.AddApplication(new() { ProcessName = discoveredApplication, FirstSeenAt = now, Decision = ApplicationDecision.Pending });
        await _sessions.SaveChangesAsync(ct);
        _tracker.Remainders = fractions;
        _tracker.Timestamp = stamp;
        var group = current is null ? null : grouping.Resolve(current)?.Group;
        _tracker.Status = new(now, name, group?.Id, group?.Name, current?.AccumulatedSeconds ?? 0,
            group == null ? previous.LastTrackedAt : now, pending, current?.Id);
        return discoveredApplication;
    }

    public async Task RecoverAsync(CancellationToken ct = default)
    {
        foreach (var row in await _sessions.GetActiveAsync(ct, includePending: true)) await Finish(row, ct);
        await _sessions.SaveChangesAsync(ct);
        _tracker.Reset();
    }

    public async Task<IReadOnlyList<Session>> GetActiveSessionsAsync(CancellationToken ct = default)
    {
        return await _sessions.GetActiveAsync(ct);
    }

    public async Task<IReadOnlyList<Session>> GetSessionsAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
    {
        return await _sessions.GetRangeAsync(fromUtc, toUtc, ct);
    }

    public async Task AssignGroupAsync(Guid id, Guid? groupId, CancellationToken ct = default)
    {
        Session session = await FindSessionAsync(id, ct);
        if (!SessionGrouping.CanAssign(session))
            throw new ArgumentException("Группу можно назначить сессии браузера.");

        var groups = await _groups.GetAllAsync(ct);
        if (groupId.HasValue && !groups.Any(group => !group.IsDeleted && group.Id == groupId))
            throw new KeyNotFoundException("Группа не найдена.");

        session.AssignedGroupId = groupId;
        await _sessions.SaveChangesAsync(ct);

        var status = _tracker.Status;
        if (status.SessionId == id)
        {
            var group = new SessionGrouping(groups).Resolve(session)?.Group;
            _tracker.Status = status with
            {
                GroupId = group?.Id,
                Group = group?.Name,
                LastTrackedAt = group == null ? status.LastTrackedAt : status.SampledAt
            };
        }
    }

    public async Task EndSessionAsync(Guid id, CancellationToken ct = default)
    {
        Session session = await FindSessionAsync(id, ct);
        if (!session.IsActive) return;

        await Finish(session, ct, keep: true);
        await _sessions.SaveChangesAsync(ct);
        ForgetSession(id);
    }

    private async Task<Session> FindSessionAsync(Guid id, CancellationToken ct) =>
        await _sessions.GetByIdAsync(id, ct) ?? throw new KeyNotFoundException("Сессия не найдена.");

    private void ForgetSession(Guid id)
    {
        _tracker.Remainders.Remove(id);
        var status = _tracker.Status;
        if (status.SessionId == id)
            _tracker.Status = new(SampledAt: status.SampledAt, LastTrackedAt: status.LastTrackedAt);
    }

    public async Task RemoveSessionAsync(Guid id, CancellationToken ct = default)
    {
        Session? session = await _sessions.GetByIdAsync(id, ct);
        if (session != null)
        {
            await _sessions.DeleteAsync(session, ct);
            await _sessions.SaveChangesAsync(ct);
            ForgetSession(id);
        }
    }
}
