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

        // Строим маппинг: ProcessName -> GroupId
        Dictionary<string, Guid> processToGroup = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string> processDisplayNames = new(StringComparer.OrdinalIgnoreCase);
        List<(string ResourceName, Guid GroupId, string DisplayName)> websiteTasks = new();

        foreach (Group group in groups.Where(g => !g.IsDeleted))
        {
            foreach (GroupTask task in group.Tasks.Where(t => t.IsEnabled))
            {
                if (!processToGroup.ContainsKey(task.ProcessName))
                    processToGroup[task.ProcessName] = group.Id;

                if (!processDisplayNames.ContainsKey(task.ProcessName))
                    processDisplayNames[task.ProcessName] = task.DisplayName;

                if (TrackedResource.IsWebsite(task.ProcessName))
                    websiteTasks.Add((task.ProcessName, group.Id, task.DisplayName));
            }
        }

        Dictionary<Guid, Group> groupMap = groups.ToDictionary(g => g.Id, g => g);

        // Считаем по группам
        Dictionary<Guid, long> totalByGroup = new();
        // Считаем по приложениям внутри групп: GroupId -> (ProcessName -> Seconds)
        Dictionary<Guid, Dictionary<string, long>> appsByGroup = new();
        Dictionary<DateTime, Dictionary<Guid, long>> byDay = new();

        foreach (Session session in sessions)
        {
            string? configuredDisplayName = null;
            if (!processToGroup.TryGetValue(session.ProcessName, out Guid groupId))
            {
                var matchingTask = websiteTasks
                    .Where(t => TrackedResource.Matches(t.ResourceName, session.ProcessName))
                    .OrderByDescending(t => TrackedResource.WebsiteSpecificity(t.ResourceName))
                    .FirstOrDefault();
                if (matchingTask == default)
                    continue;

                groupId = matchingTask.GroupId;
                configuredDisplayName = matchingTask.DisplayName;
            }

            if (!groupMap.ContainsKey(groupId) || groupMap[groupId].IsDeleted)
                continue;
            if (query.GroupId.HasValue && query.GroupId.Value != groupId)
                continue;

            processDisplayNames[session.ProcessName] = configuredDisplayName
                ?? processDisplayNames.GetValueOrDefault(session.ProcessName)
                ?? session.ProcessName;

            // Фильтрация по UTC-границам (они уже соответствуют локальным дням)
            if (session.StartedAt < fromUtc || session.StartedAt >= toUtc)
                continue;

            long seconds = session.AccumulatedSeconds;
            if (seconds <= 0) continue;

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

        return new StatsResult(groupStats, timeline, processDisplayNames, DateOnly.FromDateTime(fromUtc.ToLocalTime()));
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