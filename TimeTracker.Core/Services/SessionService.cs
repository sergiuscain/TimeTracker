using Microsoft.Extensions.Logging;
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

    public SessionService(
        IProcessWatcher watcher,
        IGroupRepository groups,
        ISessionRepository sessions,
        ILogger<SessionService> logger)
    {
        _watcher = watcher;
        _groups = groups;
        _sessions = sessions;
        _logger = logger;
    }

    public async Task TickAsync(CancellationToken ct = default)
    {
        DateTime now = DateTime.UtcNow;
        IReadOnlyCollection<RunningProcess> running = _watcher.GetRunningProcesses();
        List<string> processNames = running
            .Select(p => p.ProcessName)
            .Distinct()
            .ToList();

        IReadOnlyList<Group> affectedGroups = await _groups.GetByProcessNamesAsync(processNames, ct);
        HashSet<Guid> affectedGroupIds = affectedGroups.Select(g => g.Id).ToHashSet();

        IReadOnlyList<Session> activeSessions = await _sessions.GetActiveAsync(ct);
        Dictionary<Guid, Session> activeByGroup = activeSessions.ToDictionary(s => s.GroupId);

        // 1. Группа активна, сессии нет → стартуем
        foreach (Group group in affectedGroups)
        {
            if (activeByGroup.ContainsKey(group.Id))
                continue;

            Session session = new Session
            {
                GroupId = group.Id,
                StartedAt = now,
                LastHeartbeatAt = now,
                IsActive = true
            };
            await _sessions.AddAsync(session, ct);
            _logger.LogInformation("Session started for group {Group} ({GroupId})", group.Name, group.Id);
        }

        // 2. Группа активна, сессия есть → тикаем heartbeat
        foreach (Group group in affectedGroups)
        {
            if (!activeByGroup.TryGetValue(group.Id, out Session? session))
                continue;

            long delta = (long)(now - session.LastHeartbeatAt).TotalSeconds;
            if (delta > 0)
            {
                session.AccumulatedSeconds += delta;
                session.LastHeartbeatAt = now;
                _sessions.Update(session);
            }
        }

        // 3. Группа неактивна, сессия активна → закрываем
        foreach (Session session in activeSessions)
        {
            if (affectedGroupIds.Contains(session.GroupId))
                continue;

            session.IsActive = false;
            session.EndedAt = session.LastHeartbeatAt; // не now: точнее, если приложение проспало
            _sessions.Update(session);
            _logger.LogInformation("Session ended for group {GroupId}, {Seconds}s",
                session.GroupId, session.AccumulatedSeconds);
        }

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
            session.EndedAt = session.LastHeartbeatAt; // закрываем по последнему heartbeat, а не по now
            _sessions.Update(session);
            _logger.LogWarning("Recovered dangling session {SessionId} for group {GroupId}, ended at {EndedAt}",
                session.Id, session.GroupId, session.LastHeartbeatAt);
        }

        await _sessions.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Session>> GetActiveSessionsAsync(CancellationToken ct = default)
    {
        return await _sessions.GetActiveAsync(ct);
    }

    public Task<StatsResult> GetStatsAsync(StatsQuery query, CancellationToken ct = default)
    {
        throw new NotImplementedException("Шаг 7");
    }
}