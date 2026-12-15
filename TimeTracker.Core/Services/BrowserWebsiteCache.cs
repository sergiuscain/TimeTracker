namespace TimeTracker.Core.Services;

public sealed class BrowserWebsiteCache
{
    private readonly object _sync = new();
    private readonly Dictionary<int, CachedWebsite> _websites = [];

    public string? GetOrRemember(int processId, DateTime processStartedAtUtc, string? observedHost)
    {
        lock (_sync)
        {
            if (!string.IsNullOrWhiteSpace(observedHost))
            {
                _websites[processId] = new(processStartedAtUtc, observedHost);
                return observedHost;
            }

            if (!_websites.TryGetValue(processId, out CachedWebsite? cached))
                return null;

            if (cached.ProcessStartedAtUtc != processStartedAtUtc)
            {
                _websites.Remove(processId);
                return null;
            }

            return cached.Host;
        }
    }

    private sealed record CachedWebsite(DateTime ProcessStartedAtUtc, string Host);
}
