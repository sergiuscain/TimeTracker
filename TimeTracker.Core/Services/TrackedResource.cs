namespace TimeTracker.Core.Services;

public static class TrackedResource
{
    public const string WebsitePrefix = "website:";

    public static bool IsWebsite(string resourceName) =>
        resourceName.StartsWith(WebsitePrefix, StringComparison.OrdinalIgnoreCase);

    public static bool TryGetWebsiteHost(string resourceName, out string host)
    {
        host = string.Empty;
        if (!IsWebsite(resourceName))
            return false;

        string value = resourceName[WebsitePrefix.Length..].Trim();
        if (!Uri.TryCreate(
                value.Contains("://", StringComparison.Ordinal) ? value : $"https://{value}",
                UriKind.Absolute,
                out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.IdnHost))
        {
            return false;
        }

        host = uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        return Uri.CheckHostName(host) != UriHostNameType.Unknown;
    }

    public static string NormalizeTaskName(string resourceName)
    {
        string trimmed = resourceName.Trim();
        if (!IsWebsite(trimmed))
            return trimmed.ToLowerInvariant();

        if (!TryGetWebsiteHost(trimmed, out string host))
            throw new ArgumentException("A valid website domain is required", nameof(resourceName));

        return $"{WebsitePrefix}{host}";
    }

    public static bool Matches(string configuredName, string activeName)
    {
        if (string.Equals(configuredName, activeName, StringComparison.OrdinalIgnoreCase))
            return true;

        if (!TryGetWebsiteHost(configuredName, out string configuredHost) ||
            !TryGetWebsiteHost(activeName, out string activeHost))
        {
            return false;
        }

        return activeHost.Equals(configuredHost, StringComparison.OrdinalIgnoreCase) ||
               activeHost.EndsWith($".{configuredHost}", StringComparison.OrdinalIgnoreCase);
    }

    public static int WebsiteSpecificity(string resourceName) =>
        TryGetWebsiteHost(resourceName, out string host) ? host.Length : -1;
}
