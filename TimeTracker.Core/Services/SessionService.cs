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

    private async Task Finish(Session session, CancellationToken ct, bool split = false)
    {
        if (!split && session.AccumulatedSeconds < _options.CurrentValue.MinActiveSessionDurationSeconds)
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
        Group? Match(string name) => groups.Where(g => !g.IsDeleted)
            .SelectMany(g => g.Tasks.Where(t => t.IsEnabled && TrackedResource.Matches(t.ProcessName, name))
                .Select(t => (Group: g, Rule: t.ProcessName)))
            .OrderByDescending(x => TrackedResource.WebsiteSpecificity(x.Rule))
            .Select(x => x.Group).FirstOrDefault();

        string? name = process?.ProcessName;
        if (process?.Browser is string browser && (!TrackedResource.IsWebsite(process.ProcessName) || Match(process.ProcessName) == null))
            name = options.BrowserFallback ? browser : null;
        var group = name == null ? null : Match(name);
        bool pending = false;
        string? discoveredApplication = null;
        // Website observations and browser fallback keep their existing rule-only behavior.
        if (group == null && process is { Browser: null } && name is not null &&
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
        if (group == null && !pending) name = null;

        var fractions = new Dictionary<Guid, long>();
        Session? current = null;
        long carry = 0;
        var start = now;
        foreach (var row in active)
        {
            bool selected = row.ProcessName == name;
            bool continuous = !gap && selected && previous.Resource == name && row.LastHeartbeatAt == previous.SampledAt;
            long fraction = _tracker.Remainders.GetValueOrDefault(row.Id);
            if (continuous && row.LastHeartbeatAt < midnight)
            {
                long before = Math.Clamp((midnight - row.LastHeartbeatAt).Ticks, 0, elapsed.Ticks);
                row.AccumulatedSeconds += (fraction + before) / TimeSpan.TicksPerSecond;
                carry = (fraction + before) % TimeSpan.TicksPerSecond + elapsed.Ticks - before;
                row.LastHeartbeatAt = midnight;
                await Finish(row, ct, split: true);
                start = midnight;
                continue;
            }
            if (gap || row.StartedAt < midnight || (!continuous && (now - row.LastHeartbeatAt).TotalSeconds > options.GracePeriodSeconds))
            {
                await Finish(row, ct);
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
                current = new Session { ProcessName = name, DisplayName = name.Replace(TrackedResource.WebsitePrefix, ""), StartedAt = start };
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
        _tracker.Status = new(now, name, group?.Id, group?.Name, current?.AccumulatedSeconds ?? 0,
            group == null ? previous.LastTrackedAt : now, pending);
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

    public async Task RemoveSessionAsync(Guid id, CancellationToken ct = default)
    {
        Session? session = await _sessions.GetByIdAsync(id, ct);
        if (session != null)
        {
            await _sessions.DeleteAsync(session, ct);
            await _sessions.SaveChangesAsync(ct);
        }
    }
}