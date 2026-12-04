using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Dtos;
using TimeTracker.Core.Entities;
using TimeTracker.Core.Enums;

namespace TimeTracker.Core.Services;

public class StatsService : IStatsService
{
    private readonly ISessionRepository _sessions;
    private readonly IGroupRepository _groups;

    public StatsService(ISessionRepository sessions, IGroupRepository groups)
    {
        _sessions = sessions;
        _groups = groups;
    }

    public async Task<StatsResult> GetStatsAsync(StatsQuery query, CancellationToken ct = default)
    {
        (DateTime fromUtc, DateTime toUtc) = ResolveRange(query);

        // Получаем только нужные сессии. 
        // Примечание: для огромных периодов (All) это может нагружать память, 
        // но для Day/Week/Month это работает мгновенно.
        IReadOnlyList<Session> sessions = await _sessions.GetRangeAsync(fromUtc, toUtc, query.GroupId, ct);
        IReadOnlyList<Group> groups = await _groups.GetAllAsync(ct);

        Dictionary<Guid, Group> groupMap = groups.ToDictionary(g => g.Id, g => g);

        Dictionary<Guid, long> totalByGroup = new();
        Dictionary<DateTime, Dictionary<Guid, long>> byDay = new();

        foreach (Session session in sessions)
        {
            // Игнорируем сессии, группа которых была удалена (soft delete)
            if (!groupMap.ContainsKey(session.GroupId) || groupMap[session.GroupId].IsDeleted)
                continue;

            IEnumerable<(DateTime Day, long Seconds)> segments = SplitByDay(session, fromUtc, toUtc);

            foreach ((DateTime day, long seconds) in segments)
            {
                if (seconds <= 0) continue;

                totalByGroup[session.GroupId] = totalByGroup.GetValueOrDefault(session.GroupId) + seconds;

                if (!byDay.ContainsKey(day))
                    byDay[day] = new Dictionary<Guid, long>();

                byDay[day][session.GroupId] = byDay[day].GetValueOrDefault(session.GroupId) + seconds;
            }
        }

        List<GroupStat> groupStats = totalByGroup
            .Select(kv => new GroupStat(
                kv.Key,
                groupMap[kv.Key].Name,
                groupMap[kv.Key].Color,
                kv.Value))
            .OrderByDescending(g => g.TotalSeconds)
            .ToList();

        List<TimelinePoint> timeline = byDay
            .OrderBy(kv => kv.Key)
            .Select(kv => new TimelinePoint(kv.Key, kv.Value)) // kv.Value уже Dictionary<Guid, long>
            .ToList();

        return new StatsResult(groupStats, timeline);
    }

    /// <summary>
    /// Режет сессию на отрезки по календарным дням (UTC).
    /// Корректно обрабатывает сессии, пересекающие полночь, и ограничивает их запросным диапазоном [fromUtc, toUtc].
    /// </summary>
    private static IEnumerable<(DateTime Day, long Seconds)> SplitByDay(
        Session session, DateTime fromUtc, DateTime toUtc)
    {
        // Если сессия активна, но мы запрашиваем прошлый период, 
        // мы не должны использовать DateTime.UtcNow, мы ограничиваемся toUtc.
        DateTime effectiveEnd = session.EndedAt ?? DateTime.UtcNow;

        DateTime start = session.StartedAt > fromUtc ? session.StartedAt : fromUtc;
        DateTime end = effectiveEnd < toUtc ? effectiveEnd : toUtc;

        if (end <= start)
            yield break;

        DateTime cursor = start;
        while (cursor < end)
        {
            DateTime dayEnd = cursor.Date.AddDays(1);
            DateTime segmentEnd = end < dayEnd ? end : dayEnd;
            long seconds = (long)(segmentEnd - cursor).TotalSeconds;

            if (seconds > 0)
                yield return (cursor.Date, seconds);

            cursor = segmentEnd;
        }
    }

    private static (DateTime FromUtc, DateTime ToUtc) ResolveRange(StatsQuery query)
    {
        DateTime now = DateTime.UtcNow;

        if (query.From.HasValue && query.To.HasValue)
            return (query.From.Value, query.To.Value);

        return query.Period switch
        {
            StatsPeriod.Day => (now.Date, now.Date.AddDays(1)),
            StatsPeriod.Week => GetWeekRange(now),
            StatsPeriod.Month => (
                new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1)),
            StatsPeriod.Year => (
                new DateTime(now.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(now.Year + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            StatsPeriod.All => (new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc), now),
            _ => (now.Date, now.Date.AddDays(1))
        };
    }

    /// <summary>
    /// Возвращает диапазон с понедельника (00:00) по следующий понедельник (00:00).
    /// </summary>
    private static (DateTime, DateTime) GetWeekRange(DateTime now)
    {
        // Определяем, сколько дней нужно отнять, чтобы получить понедельник
        int daysToMonday = now.DayOfWeek == DayOfWeek.Sunday ? 6 : (int)now.DayOfWeek - 1;
        DateTime start = now.Date.AddDays(-daysToMonday);
        return (start, start.AddDays(7));
    }
}