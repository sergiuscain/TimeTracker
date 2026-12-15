using System.Diagnostics;
using System.Runtime.InteropServices;
using TimeTracker.Core.Services;

using System.Windows.Automation;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Infrastructure.ProcessWatcher;

public class WindowsProcessWatcher : IProcessWatcher
{
    private readonly BrowserWebsiteCache _websiteCache = new();

    // --- P/Invoke для работы с окнами Windows ---
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public IReadOnlyCollection<RunningProcess> GetRunningProcesses()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero) return [];
        GetWindowThreadProcessId(window, out uint pid);
        try
        {
            using var process = Process.GetProcessById((int)pid);
            string name = process.ProcessName.ToLowerInvariant();
            var start = process.StartTime.ToUniversalTime();
            if (!IsKnownBrowser(name)) return [new(name, name, start)];
            var host = _websiteCache.GetOrRemember((int)pid, start, TryGetWebsiteHost(window));
            if (GetForegroundWindow() != window) return [];
            return host is null ? [new(name, name, start, name)]
                : [new(TrackedResource.WebsitePrefix + host, host, start, name)];
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return []; // window closed or inaccessible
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
        catch (COMException)
        {
            // UI Automation can fail while a browser window or its controls are changing.
        }
        catch (ElementNotAvailableException)
        {
            // The accessibility element may disappear during navigation.
        }
        catch (InvalidOperationException)
        {
            // Some browser accessibility providers invalidate elements during navigation.
        }
        catch (TimeoutException)
        {
            // A delayed accessibility provider must not block the monitoring loop.
        }

        return null;
    }

    private static bool IsKnownBrowser(string processName) =>
        processName is "chrome" or "msedge" or "firefox" or "browser" or "yandex" or
            "opera" or "opera_gx" or "brave" or "vivaldi" or "arc" or "waterfox" or
            "librewolf" or "tor" or "floorp" or "zen" or "sidekick" or "maxthon" or
            "avastbrowser" or "chromium" or "iexplore" or "palemoon" or "thorium" or
            "iridium" or "coc_coc";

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