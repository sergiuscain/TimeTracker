using System.Diagnostics;
using System.Runtime.InteropServices;
using TimeTracker.Core.Services;

using System.Windows.Automation;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Infrastructure.ProcessWatcher;

public class WindowsProcessWatcher : IProcessWatcher
{
    private readonly BrowserWebsiteCache _websiteCache = new();

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    private static IntPtr GetVisibleForegroundWindow()
    {
        var window = GetForegroundWindow();
        return window != IntPtr.Zero && IsWindowVisible(window) && !IsIconic(window) ? window : IntPtr.Zero;
    }

    public IReadOnlyCollection<RunningProcess> GetRunningProcesses()
    {
        var window = GetVisibleForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint pid) == 0) return [];
        try
        {
            using var process = Process.GetProcessById((int)pid);
            string name = process.ProcessName.ToLowerInvariant();
            if (name == "explorer") return [];

            var start = process.StartTime.ToUniversalTime();
            var isBrowser = TrackedResource.IsKnownBrowser(name);
            var observedHost = isBrowser ? TryGetWebsiteHost(window) : null;
            if (GetVisibleForegroundWindow() != window) return [];
            if (!isBrowser) return [new(name, name, start)];

            var host = _websiteCache.GetOrRemember((int)pid, start, observedHost);
            return host is null ? [new(name, name, start, name)]
                : [new(TrackedResource.WebsitePrefix + host, host, start, name, WebsiteFromCache: observedHost is null)];
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return [];
        }
    }

    private static bool IsAddressBar(AutomationElement element, AutomationElement window)
    {
        if (element.Current.IsPassword || element.Current.IsOffscreen || element.Current.HasKeyboardFocus ||
            !ContainsAddressBarHint($"{element.Current.AutomationId} {element.Current.Name}")) return false;
        // Never take an editable field inside page content, even with an address-like label.
        var walker = TreeWalker.RawViewWalker;
        for (var parent = walker.GetParent(element); parent != null; parent = walker.GetParent(parent))
        {
            if (parent.Current.ControlType == ControlType.Document) return false;
            if (Automation.Compare(parent, window)) return true;
        }
        return false;
    }

    private static string? TryGetWebsiteHost(IntPtr windowHandle)
    {
        try
        {
            AutomationElement window = AutomationElement.FromHandle(windowHandle);
            AutomationElementCollection editControls = window.FindAll(
                TreeScope.Descendants,
                new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox)));


            foreach (AutomationElement element in editControls)
            {
                if (!IsAddressBar(element, window) || !element.TryGetCurrentPattern(ValuePattern.Pattern, out object valuePattern))
                    continue;

                string? value = ((ValuePattern)valuePattern).Current.Value;
                if (string.IsNullOrWhiteSpace(value) ||
                    !Uri.TryCreate(value, UriKind.Absolute, out Uri? address) ||
                    (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps) ||
                    !TrackedResource.TryGetWebsiteHost($"{TrackedResource.WebsitePrefix}{value}", out string host))
                {
                    continue;
                }

                return host;
            }
            return null;
        }
        catch (Exception ex) when (ex is COMException or ElementNotAvailableException or
            InvalidOperationException or TimeoutException or NotImplementedException)
        {
            return null;
        }
    }

    private static bool ContainsAddressBarHint(string identity) =>
        identity.Contains("адрес", StringComparison.OrdinalIgnoreCase) ||
        identity.Contains("url", StringComparison.OrdinalIgnoreCase) ||
        identity.Contains("address", StringComparison.OrdinalIgnoreCase) ||
        identity.Contains("omnibox", StringComparison.OrdinalIgnoreCase) ||
        identity.Contains("location", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyCollection<RunningProcess> GetAllProcesses()
    {
        List<RunningProcess> result = new List<RunningProcess>();

        foreach (Process p in System.Diagnostics.Process.GetProcesses())
        {
            try
            {
                // ОПТИМИЗАЦИЯ 1: Берем только процессы с графическим окном.
                // Это мгновенно отсекает системный мусор (svchost, services, csrss и т.д.)
                // и оставляет только реальные приложения (браузеры, IDE, игры, мессенджеры).
                if (p.MainWindowHandle == IntPtr.Zero)
                {
                    p.Dispose();
                    continue;
                }

                string name = p.ProcessName.ToLowerInvariant();
                DateTime startTime = p.StartTime.ToUniversalTime();

                string displayName = name;
                try
                {
                    // Пытаемся получить красивое имя. Для GUI-приложений MainModule обычно доступен.
                    string? fileDescription = p.MainModule?.FileVersionInfo?.FileDescription;
                    if (!string.IsNullOrWhiteSpace(fileDescription))
                    {
                        displayName = fileDescription;
                    }
                }
                catch
                {
                    // Если вдруг доступ запрещен, просто оставляем ProcessName
                }

                result.Add(new RunningProcess(name, displayName, startTime));
            }
            catch
            {
                // Процесс мог завершиться прямо во время итерации — просто игнорируем
            }
            finally
            {
                p.Dispose();
            }
        }

        // Сортируем по красивому имени для удобства поиска на фронте
        return result
            .DistinctBy(x => x.ProcessName)
            .OrderBy(x => x.DisplayName)
            .ToList();
    }
}