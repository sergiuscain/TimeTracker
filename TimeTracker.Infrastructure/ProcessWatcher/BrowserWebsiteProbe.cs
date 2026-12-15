using TimeTracker.Core.Abstractions;
using TimeTracker.Core.Services;

namespace TimeTracker.Infrastructure.ProcessWatcher;

internal enum BrowserUrlSource
{
    AddressBar,
    Document
}

internal sealed record BrowserUrlReading(BrowserUrlSource Source, int[] ElementId, string? Url);

internal enum BrowserDocumentNode
{
    Other,
    WebArea,
    TabWebView,
    ContentsContainer,
    MultiContentsView,
    Window
}

internal static class BrowserWebsiteProbe
{
    public static BrowserUrlReading? SelectAddressBar(
        IEnumerable<(BrowserUrlReading Reading, bool IsFocused)> candidates)
    {
        BrowserUrlReading? visible = null;
        BrowserUrlReading? selected = null;
        foreach (var (candidate, isFocused) in candidates)
        {
            if (isFocused) return candidate with { Url = null };
            visible ??= candidate;
            if (!TryReadHost(candidate.Url, out _)) continue;
            if (selected != null && selected.Url != candidate.Url)
                return candidate with { Url = null };
            selected ??= candidate;
        }

        return selected ?? (visible == null ? null : visible with { Url = null });
    }

    public static T? SelectTabDocument<T>(
        IEnumerable<T> focusPath, Func<T, BrowserDocumentNode> classify, Func<T, bool> hasOneVisibleTabPane)
        where T : class
    {
        T? webArea = null;
        var previous = BrowserDocumentNode.Other;
        bool confirmed = false;
        foreach (var node in focusPath)
        {
            var kind = classify(node);
            if (kind == BrowserDocumentNode.Window)
                return confirmed ? webArea : null;

            if (kind == BrowserDocumentNode.WebArea)
            {
                // Focus may be inside a child frame. The outer web area must
                // independently reach the browser's native tab container.
                webArea = node;
                confirmed = false;
            }
            else if (!confirmed && (previous, kind) is not
                ((BrowserDocumentNode.WebArea, BrowserDocumentNode.TabWebView) or
                 (BrowserDocumentNode.TabWebView, BrowserDocumentNode.ContentsContainer) or
                 (BrowserDocumentNode.ContentsContainer, BrowserDocumentNode.MultiContentsView)))
            {
                webArea = null;
            }

            if (kind == BrowserDocumentNode.MultiContentsView && webArea != null && !confirmed)
                confirmed = hasOneVisibleTabPane(node);
            previous = kind;
        }

        return null;
    }

    public static BrowserDocumentNode ClassifyChromiumNode(
        string framework, bool isDocument, string? automationId, string className)
    {
        if (framework != "Chrome") return BrowserDocumentNode.Other;
        if (isDocument && automationId == "RootWebArea") return BrowserDocumentNode.WebArea;

        // Chromium has other WebViews for browser panels. Require the tab-specific
        // native Views path before asking a web area's ValuePattern for its URL.
        return className switch
        {
            "ContentsWebView" => BrowserDocumentNode.TabWebView,
            "ContentsContainerView" or "Chrome_WidgetWin_1" => BrowserDocumentNode.ContentsContainer,
            "MultiContentsView" => BrowserDocumentNode.MultiContentsView,
            _ => BrowserDocumentNode.Other
        };
    }

    public static IReadOnlyCollection<RunningProcess> ReadProcess(
        string browser, DateTime start, Func<string?> readHost, Func<bool> isStillForeground)
    {
        var host = readHost();
        if (!isStillForeground()) return [];
        return host == null ? [new(browser, browser, start, browser)]
            : [new(TrackedResource.WebsitePrefix + host, host, start, browser)];
    }

    public static string? ReadHost(
        Func<BrowserUrlReading?> readAddressBar,
        Func<BrowserUrlReading?> readDocument)
    {
        // A visible address bar may contain an edit in progress. A reading with
        // no URL blocks the fallback, while a missing bar allows it.
        BrowserUrlReading? Read() => readAddressBar() ?? readDocument();

        var first = Read();
        if (first == null || !TryReadHost(first.Url, out var host))
            return null;

        // Read again because the foreground HWND can stay the same during
        // a tab switch or navigation. Keep both observations local to this sample.
        var second = Read();
        return second != null && first.Source == second.Source && first.Url == second.Url &&
            first.ElementId.SequenceEqual(second.ElementId) ? host : null;
    }

    private static bool TryReadHost(string? url, out string host)
    {
        host = string.Empty;
        return Uri.TryCreate(url, UriKind.Absolute, out var address) &&
            (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps) &&
            TrackedResource.TryGetWebsiteHost(TrackedResource.WebsitePrefix + url, out host);
    }
}
