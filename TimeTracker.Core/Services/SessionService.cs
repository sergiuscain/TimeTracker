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

    // 120 секунд ожидания перед закрытием сессии при неактивности
    private readonly TimeSpan _gracePeriod;

    public SessionService(
        IProcessWatcher watcher,
        IGroupRepository groups,
        ISessionRepository sessions,
        ILogger<SessionService> logger,
        IOptions<TimeTrackerOptions> options)
    {
        _watcher = watcher;
        _groups = groups;
        _sessions = sessions;
        _logger = logger;

        // Инициализируем период из настроек (по умолчанию 120 сек)
        _gracePeriod = TimeSpan.FromSeconds(options.Value.GracePeriodSeconds);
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

        // 1. Группа активна, сессии нет → стартуем новую
        foreach (Group group in affectedGroups)
        {
            bool hasActiveSession = activeSessions.Any(s => s.GroupId == group.Id);
            if (hasActiveSession)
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

        // Перечитываем активные сессии, чтобы включить только что созданные
        activeSessions = await _sessions.GetActiveAsync(ct);

        // 2. Группа активна → тикаем heartbeat и накапливаем время
        // (Если группа неактивна, мы просто ничего не делаем, время НЕ накапливается, но сессия не закрывается сразу)
        foreach (Session session in activeSessions)
        {
            if (affectedGroupIds.Contains(session.GroupId))
            {
                long delta = (long)(now - session.LastHeartbeatAt).TotalSeconds;
                if (delta > 0)
                {
                    session.AccumulatedSeconds += delta;
                    session.LastHeartbeatAt = now;
                    _sessions.Update(session);
                }
            }
        }

        // 3. Группа неактивна И прошло больше gracePeriod с последнего реального heartbeat → закрываем
        foreach (Session session in activeSessions)
        {
            if (affectedGroupIds.Contains(session.GroupId))
                continue; // Эта сессия сейчас активна, пропускаем

            if ((now - session.LastHeartbeatAt) > _gracePeriod)
            {
                session.IsActive = false;
                // Закрываем ровно на момент последнего реального действия, без накрутки!
                session.EndedAt = session.LastHeartbeatAt;
                _sessions.Update(session);
                _logger.LogInformation("Session ended for group {GroupId} after grace period. Total: {Seconds}s",
                    session.GroupId, session.AccumulatedSeconds);
            }
        }

        await _sessions.SaveChangesAsync(ct);
    }

    public async Task RecoverAsync(CancellationToken ct = default)
    {
        // Эта логика идеально ложится на новую концепцию: 
        // если приложение упало, мы закроем все висящие сессии ровно на момент их последнего heartbeat.
        IReadOnlyList<Session> active = await _sessions.GetActiveAsync(ct);
        if (active.Count == 0)
            return;

        foreach (Session session in active)
        {
            session.IsActive = false;
            session.EndedAt = session.LastHeartbeatAt;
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