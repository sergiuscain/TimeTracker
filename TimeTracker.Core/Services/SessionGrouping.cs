using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Services;

public sealed class SessionGrouping
{
    public sealed record Attribution(Group Group, GroupTask? Rule);

    private readonly Dictionary<Guid, Group> _groups;
    private readonly Dictionary<string, Attribution> _exact = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Attribution> _websiteRules = [];
    private readonly Dictionary<string, Attribution?> _websiteMatches = new(StringComparer.OrdinalIgnoreCase);

    public SessionGrouping(IEnumerable<Group> groups)
    {
        _groups = groups.Where(group => !group.IsDeleted).ToDictionary(group => group.Id);
        foreach (var group in _groups.Values)
        {
            foreach (var task in group.Tasks.Where(task => task.IsEnabled))
            {
                var attribution = new Attribution(group, task);
                if (_exact.TryAdd(task.ProcessName, attribution) && TrackedResource.IsWebsite(task.ProcessName))
                    _websiteRules.Add(attribution);
            }
        }
        _websiteRules.Sort((left, right) => TrackedResource.WebsiteSpecificity(right.Rule!.ProcessName)
            .CompareTo(TrackedResource.WebsiteSpecificity(left.Rule!.ProcessName)));
    }

    public static bool CanAssign(Session session) =>
        TrackedResource.IsWebsite(session.ProcessName) || TrackedResource.IsKnownBrowser(session.ProcessName);

    public Attribution? Match(string name)
    {
        if (_exact.TryGetValue(name, out var exact)) return exact;
        if (!TrackedResource.IsWebsite(name)) return null;
        if (!_websiteMatches.TryGetValue(name, out var match))
        {
            match = _websiteRules.Find(rule => TrackedResource.Matches(rule.Rule!.ProcessName, name));
            _websiteMatches[name] = match;
        }
        return match;
    }

    public Attribution? Resolve(Session session)
    {
        if (session.AssignedGroupId is Guid id && _groups.TryGetValue(id, out var group))
            return new(group, null);
        return Match(session.ProcessName)
            ?? (session.BrowserFallbackProcessName is string browser ? Match(browser) : null);
    }
}
