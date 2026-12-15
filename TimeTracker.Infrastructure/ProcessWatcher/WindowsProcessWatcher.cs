using System.Diagnostics;
using System.Runtime.InteropServices;

using System.Windows.Automation;
using TimeTracker.Core.Abstractions;

namespace TimeTracker.Infrastructure.ProcessWatcher;

public class WindowsProcessWatcher : IProcessWatcher
{
    // --- P/Invoke для работы с окнами Windows ---
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    public IReadOnlyCollection<RunningProcess> GetRunningProcesses()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint pid) == 0) return [];
        try
        {
            using var process = Process.GetProcessById((int)pid);
            string name = process.ProcessName.ToLowerInvariant();
            var start = process.StartTime.ToUniversalTime();
            if (!IsKnownBrowser(name)) return [new(name, name, start)];
            return BrowserWebsiteProbe.ReadProcess(name, start, () => TryGetWebsiteHost(window), () =>
                GetWindowThreadProcessId(window, out uint currentPid) != 0 && currentPid == pid &&
                GetForegroundWindow() == window);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return []; // window closed or inaccessible
        }
    }

    private static bool IsAddressBar(AutomationElement element, AutomationElement window)
    {
        if (element.Current.IsPassword || element.Current.IsOffscreen ||
            !ContainsAddressBarHint($"{element.Current.AutomationId} {element.Current.Name}")) return false;

        var walker = TreeWalker.RawViewWalker;
        for (var parent = walker.GetParent(element); parent != null; parent = walker.GetParent(parent))
        {
            if (Automation.Compare(parent, window)) return true;
            if (parent.Current.ControlType == ControlType.Document) return false;
        }
        return false;
    }

    private static string? TryGetWebsiteHost(IntPtr windowHandle)
    {
        try
        {
            AutomationElement window = AutomationElement.FromHandle(windowHandle);
            return BrowserWebsiteProbe.ReadHost(
                () => BrowserWebsiteProbe.SelectAddressBar(ReadAddressBars(window.FindAll(
                    TreeScope.Descendants, new AndCondition(
                        new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
                        new OrCondition(
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ComboBox)))), window)),
                () => ReadDocument(window));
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
            // UI Automation can time out while querying a delayed provider.
        }

        return null;
    }

    private static IEnumerable<(BrowserUrlReading Reading, bool IsFocused)> ReadAddressBars(
        AutomationElementCollection controls, AutomationElement window)
    {
        foreach (AutomationElement element in controls)
        {
            if (!IsAddressBar(element, window)) continue;
            var focused = element.Current.HasKeyboardFocus;
            yield return (focused
                ? new(BrowserUrlSource.AddressBar, element.GetRuntimeId(), null)
                : ReadUrl(element, BrowserUrlSource.AddressBar), focused);
        }
    }

    private static BrowserUrlReading? ReadDocument(AutomationElement window)
    {
        var document = BrowserWebsiteProbe.SelectTabDocument(
            GetFocusPath(), element => ClassifyDocumentNode(element, window),
            HasOneVisibleTabPane);
        return document == null || document.Current.IsOffscreen
            ? null
            : ReadUrl(document, BrowserUrlSource.Document);
    }

    private static IEnumerable<AutomationElement> GetFocusPath()
    {
        var walker = TreeWalker.RawViewWalker;
        for (var element = AutomationElement.FocusedElement; element != null; element = walker.GetParent(element))
            yield return element;
    }

    private static BrowserDocumentNode ClassifyDocumentNode(AutomationElement element, AutomationElement window)
    {
        if (Automation.Compare(element, window)) return BrowserDocumentNode.Window;
        var current = element.Current;
        bool isDocument = current.ControlType == ControlType.Document;
        return BrowserWebsiteProbe.ClassifyChromiumNode(
            current.FrameworkId, isDocument, isDocument ? current.AutomationId : null, current.ClassName);
    }

    private static bool HasOneVisibleTabPane(AutomationElement contents) =>
        contents.FindAll(TreeScope.Children, new AndCondition(
            new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
            new OrCondition(
                new PropertyCondition(AutomationElement.ClassNameProperty, "ContentsContainerView"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "Chrome_WidgetWin_1")))).Count == 1;

    private static BrowserUrlReading ReadUrl(AutomationElement element, BrowserUrlSource source)
    {
        string? value = element.TryGetCurrentPattern(ValuePattern.Pattern, out object pattern)
            ? ((ValuePattern)pattern).Current.Value
            : null;
        return new(source, element.GetRuntimeId(), value);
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
