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

        IReadOnlyList<Session> sessions = await _sessions.GetRangeAsync(fromUtc, toUtc, query.GroupId, ct);
        IReadOnlyList<Group> groups = await _groups.GetAllAsync(ct);

        Dictionary<Guid, Group> groupMap = groups.ToDictionary(g => g.Id, g => g);

        Dictionary<Guid, long> totalByGroup = new();
        Dictionary<DateTime, Dictionary<Guid, long>> byDay = new();

        foreach (Session session in sessions)
        {
            if (!groupMap.ContainsKey(session.GroupId) || groupMap[session.GroupId].IsDeleted)
                continue;

            IEnumerable<(DateTime LocalDay, long Seconds)> segments = SplitByDay(session, fromUtc, toUtc);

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
            .Select(kv => new TimelinePoint(kv.Key, kv.Value))
            .ToList();

        return new StatsResult(groupStats, timeline);
    }

    private static IEnumerable<(DateTime LocalDay, long Seconds)> SplitByDay(
        Session session, DateTime fromUtc, DateTime toUtc)
    {
        DateTime effectiveEnd = session.EndedAt ?? DateTime.UtcNow;

        DateTime start = session.StartedAt > fromUtc ? session.StartedAt : fromUtc;
        DateTime end = effectiveEnd < toUtc ? effectiveEnd : toUtc;

        if (end <= start)
            yield break;

        // Конвертируем в локальное время для резки по дням
        DateTime localStart = TimeZoneInfo.ConvertTimeFromUtc(start, TimeZoneInfo.Local);
        DateTime localEnd = TimeZoneInfo.ConvertTimeFromUtc(end, TimeZoneInfo.Local);

        DateTime cursor = localStart;
        while (cursor < localEnd)
        {
            DateTime dayEnd = cursor.Date.AddDays(1);
            DateTime segmentEnd = localEnd < dayEnd ? localEnd : dayEnd;
            long seconds = (long)(segmentEnd - cursor).TotalSeconds;

            if (seconds > 0)
                yield return (cursor.Date, seconds);

            cursor = segmentEnd;
        }
    }

    private static (DateTime FromUtc, DateTime ToUtc) ResolveRange(StatsQuery query)
    {
        DateTime localNow = DateTime.Now;
        int offset = query.Offset;

        DateTime localFrom, localTo;

        switch (query.Period)
        {
            case StatsPeriod.Day:
                localFrom = localNow.Date.AddDays(offset);
                localTo = localFrom.AddDays(1);
                break;

            case StatsPeriod.Week:
                int daysToMonday = localNow.DayOfWeek == DayOfWeek.Sunday ? -6 : 1 - (int)localNow.DayOfWeek;
                DateTime localMonday = localNow.Date.AddDays(daysToMonday + offset * 7);
                localFrom = localMonday;
                localTo = localMonday.AddDays(7);
                break;

            case StatsPeriod.Month:
                localFrom = new DateTime(localNow.Year, localNow.Month, 1).AddMonths(offset);
                localTo = localFrom.AddMonths(1);
                break;

            case StatsPeriod.Year:
                localFrom = new DateTime(localNow.Year, 1, 1).AddYears(offset);
                localTo = localFrom.AddYears(1);
                break;

            case StatsPeriod.All:
                localFrom = new DateTime(2000, 1, 1);
                localTo = localNow;
                break;

            default:
                localFrom = localNow.Date;
                localTo = localFrom.AddDays(1);
                break;
        }

        // Конвертируем локальное время в UTC для запроса к БД
        return (localFrom.ToUniversalTime(), localTo.ToUniversalTime());
    }
}