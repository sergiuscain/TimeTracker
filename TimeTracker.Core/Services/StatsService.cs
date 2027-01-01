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

        IReadOnlyList<Session> sessions = await _sessions.GetRangeAsync(fromUtc, toUtc, ct);
        IReadOnlyList<Group> groups = await _groups.GetAllAsync(ct);

        var grouping = new SessionGrouping(groups);
        Dictionary<Guid, Group> groupMap = groups.ToDictionary(group => group.Id);
        Dictionary<string, string> processDisplayNames = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<Guid, long> secondsByRule = new();

        // Считаем по группам
        Dictionary<Guid, long> totalByGroup = new();
        // Считаем по приложениям внутри групп: GroupId -> (ProcessName -> Seconds)
        Dictionary<Guid, Dictionary<string, long>> appsByGroup = new();
        Dictionary<DateTime, Dictionary<Guid, long>> byDay = new();

        foreach (Session session in sessions)
        {
            var attribution = grouping.Resolve(session);
            if (attribution == null) continue;
            var groupId = attribution.Group.Id;
            if (query.GroupId.HasValue && query.GroupId.Value != groupId) continue;

            string displayName = TrackedResource.IsWebsite(session.ProcessName)
                ? session.ProcessName[TrackedResource.WebsitePrefix.Length..]
                : session.ProcessName;
            processDisplayNames.TryAdd(session.ProcessName, displayName);
            if (attribution.Rule is { } rule && rule.ProcessName != session.BrowserFallbackProcessName)
                processDisplayNames[session.ProcessName] = rule.DisplayName;

            // Фильтрация по UTC-границам (они уже соответствуют локальным дням)
            if (session.StartedAt < fromUtc || session.StartedAt >= toUtc)
                continue;

            long seconds = session.AccumulatedSeconds;
            if (seconds <= 0) continue;
            if (attribution.Rule is { } appliedRule)
                secondsByRule[appliedRule.Id] = secondsByRule.GetValueOrDefault(appliedRule.Id) + seconds;

            totalByGroup[groupId] = totalByGroup.GetValueOrDefault(groupId) + seconds;

            if (!appsByGroup.ContainsKey(groupId))
                appsByGroup[groupId] = new();
            appsByGroup[groupId][session.ProcessName] =
                appsByGroup[groupId].GetValueOrDefault(session.ProcessName) + seconds;

            // Группировка по локальному дню
            DateTime localStart = TimeZoneInfo.ConvertTimeFromUtc(session.StartedAt, TimeZoneInfo.Local);
            DateTime day = localStart.Date;

            if (!byDay.ContainsKey(day))
                byDay[day] = new();
            byDay[day][groupId] = byDay[day].GetValueOrDefault(groupId) + seconds;
        }

        List<GroupStat> groupStats = totalByGroup
            .Select(kv => new GroupStat(
                kv.Key,
                groupMap[kv.Key].Name,
                groupMap[kv.Key].Color,
                kv.Value,
                appsByGroup.GetValueOrDefault(kv.Key) ?? new()))
            .OrderByDescending(g => g.TotalSeconds)
            .ToList();

        List<TimelinePoint> timeline = byDay
            .OrderBy(kv => kv.Key)
            .Select(kv => new TimelinePoint(kv.Key, kv.Value))
            .ToList();

        return new StatsResult(groupStats, timeline, processDisplayNames, DateOnly.FromDateTime(fromUtc.ToLocalTime()), secondsByRule);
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

        return (localFrom.ToUniversalTime(), localTo.ToUniversalTime());
    }
}