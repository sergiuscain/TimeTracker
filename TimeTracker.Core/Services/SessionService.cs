using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Dtos;
using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Services;

public class SessionService : ISessionService
{
    private readonly IProcessWatcher _watcher;
    private readonly IGroupRepository _groups;
    private readonly ISessionRepository _sessions;
    private readonly ILogger<SessionService> _logger;
    private readonly ActiveProcessTracker _tracker;

    private readonly TimeSpan _gracePeriod;
    private readonly int _minSessionDurationSeconds;

    public SessionService(
        IProcessWatcher watcher,
        IGroupRepository groups,
        ISessionRepository sessions,
        ILogger<SessionService> logger,
        IOptions<TimeTrackerOptions> options,
        ActiveProcessTracker tracker)
    {
        _watcher = watcher;
        _groups = groups;
        _sessions = sessions;
        _logger = logger;
        _tracker = tracker;

        _gracePeriod = TimeSpan.FromSeconds(options.Value.GracePeriodSeconds);
        _minSessionDurationSeconds = options.Value.MinActiveSessionDurationSeconds;
    }

    public async Task TickAsync(CancellationToken ct = default)
    {
        DateTime now = DateTime.UtcNow;
        IReadOnlyCollection<RunningProcess> running = _watcher.GetRunningProcesses();

        IReadOnlyList<Group> allGroups = await _groups.GetAllAsync(ct);

        Dictionary<string, Group> processToGroup = new(StringComparer.OrdinalIgnoreCase);
        foreach (Group group in allGroups.Where(g => !g.IsDeleted))
        {
            foreach (GroupTask task in group.Tasks.Where(t => t.IsEnabled))
            {
                if (!processToGroup.ContainsKey(task.ProcessName))
                    processToGroup[task.ProcessName] = group;
            }
        }

        IReadOnlyList<Session> activeSessions = await _sessions.GetActiveAsync(ct);

        Group? ResolveGroup(string resourceName)
        {
            if (processToGroup.TryGetValue(resourceName, out Group? exactGroup))
                return exactGroup;

            return allGroups
                .Where(g => !g.IsDeleted)
                .SelectMany(g => g.Tasks
                    .Where(t => t.IsEnabled && TrackedResource.Matches(t.ProcessName, resourceName))
                    .Select(t => new { Group = g, Specificity = TrackedResource.WebsiteSpecificity(t.ProcessName) }))
                .OrderByDescending(x => x.Specificity)
                .Select(x => x.Group)
                .FirstOrDefault();
        }

        // 1. Создаём сессии для ресурсов, добавленных в группы
        foreach (RunningProcess process in running)
        {
            Group? group = ResolveGroup(process.ProcessName);
            if (group is null)
                continue;

            bool hasActiveSession = activeSessions.Any(s =>
                s.ProcessName == process.ProcessName);

            if (hasActiveSession)
                continue;

            Session session = new Session
            {
                ProcessName = process.ProcessName,
                DisplayName = process.DisplayName,
                StartedAt = now,
                LastHeartbeatAt = now,
                IsActive = true
            };
            await _sessions.AddAsync(session, ct);
            _logger.LogInformation("Session started for process {Process} ({DisplayName}) in group {Group}",
                process.ProcessName, process.DisplayName, group.Name);
        }

        activeSessions = await _sessions.GetActiveAsync(ct);

        HashSet<string> currentlyActiveProcesses = running
            .Where(p => ResolveGroup(p.ProcessName) is not null)
            .Select(p => p.ProcessName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // 2. Тикаем только для процессов, которые были в фокусе непрерывно
        foreach (Session session in activeSessions)
        {
            bool wasActive = _tracker.PreviouslyActiveProcesses.Contains(session.ProcessName);
            bool isActive = currentlyActiveProcesses.Contains(session.ProcessName);

            if (isActive && wasActive)
            {
                long delta = (long)(now - session.LastHeartbeatAt).TotalSeconds;
                if (delta > 0)
                {
                    session.AccumulatedSeconds += delta;
                    session.LastHeartbeatAt = now;
                    _sessions.Update(session);
                }
            }
            else if (isActive && !wasActive)
            {
                session.LastHeartbeatAt = now;
                _sessions.Update(session);
                _logger.LogInformation("Process {Process} returned to focus, resetting heartbeat",
                    session.ProcessName);
            }
        }

        // 3. Закрываем сессии, которые перешли через полночь
        DateTime localNow = DateTime.Now;
        DateTime todayStart = localNow.Date;

        foreach (Session session in activeSessions.ToList())
        {
            DateTime localSessionStart = TimeZoneInfo.ConvertTimeFromUtc(session.StartedAt, TimeZoneInfo.Local);

            if (localSessionStart.Date < todayStart.Date)
            {
                // Закрываем сессию на границе дня
                // Не применяем MinSessionDurationSeconds — это не мусорная сессия
                session.EndedAt = now;
                session.IsActive = false;
                _sessions.Update(session);
                _logger.LogInformation("Session ended at day boundary for process {Process}. Total: {Seconds}s",
                    session.ProcessName, session.AccumulatedSeconds);
            }
        }

        // 4. Закрываем неактивные сессии (процесс не в фокусе дольше grace period)
        foreach (Session session in activeSessions)
        {
            if (currentlyActiveProcesses.Contains(session.ProcessName))
                continue;

            if ((now - session.LastHeartbeatAt) > _gracePeriod)
            {
                session.EndedAt = session.LastHeartbeatAt;

                if (session.AccumulatedSeconds < _minSessionDurationSeconds)
                {
                    await _sessions.DeleteAsync(session, ct);
                    _logger.LogInformation("Session deleted for process {Process}: too short ({Seconds}s)",
                        session.ProcessName, session.AccumulatedSeconds);
                }
                else
                {
                    session.IsActive = false;
                    _sessions.Update(session);
                    _logger.LogInformation("Session ended for process {Process}. Total: {Seconds}s",
                        session.ProcessName, session.AccumulatedSeconds);
                }
            }
        }

        _tracker.PreviouslyActiveProcesses = currentlyActiveProcesses;

        await _sessions.SaveChangesAsync(ct);
    }

    public async Task RecoverAsync(CancellationToken ct = default)
    {
        IReadOnlyList<Session> active = await _sessions.GetActiveAsync(ct);
        if (active.Count == 0)
            return;

        foreach (Session session in active)
        {
            session.IsActive = false;
            session.EndedAt = session.LastHeartbeatAt;
            _sessions.Update(session);
            _logger.LogWarning("Recovered dangling session {SessionId} for process {Process}, ended at {EndedAt}",
                session.Id, session.ProcessName, session.LastHeartbeatAt);
        }

        await _sessions.SaveChangesAsync(ct);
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

    public Task<StatsResult> GetStatsAsync(StatsQuery query, CancellationToken ct = default)
    {
        throw new NotImplementedException();
    }
}