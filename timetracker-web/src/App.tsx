import { NewApplications } from "@/components/NewApplications";
import { Focus, type Selection } from "@/components/Focus";
import { useEffect, useState } from "react";
import { invoke, isTauri } from "@tauri-apps/api/core";
import { listen } from "@tauri-apps/api/event";
import { GroupsPage } from "@/pages/GroupsPage";
import { DashboardPage } from "./pages/DashboardPage";
import { SessionsPage } from "./pages/SessionsPage";
import { AboutPage } from "./pages/AboutPage";
import { SettingsPage } from "@/pages/SettingsPage";
import { SettingsProvider } from "@/components/settings-provider";
import { useAppSettings } from "@/components/settings-context";
import {
  Clock3,
  Info,
  Layers3,
  LayoutDashboard,
  Settings2,
  Timer,
  type LucideIcon,
} from "lucide-react";
import type { CloseBehavior } from "@/api/types";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";

type Tab = "dashboard" | "sessions" | "groups" | "settings" | "about";

function AppShell() {
  const [tab, setTab] = useState<Tab>("dashboard");
  const [applicationsRevision, setApplicationsRevision] = useState(0);
  const [selection, select] = useState<Selection>();
  function open(selection: Selection) { select(selection); setTab("sessions"); }
  const [closeDialogOpen, setCloseDialogOpen] = useState(false);
  const [rememberCloseChoice, setRememberCloseChoice] = useState(true);
  const [closing, setClosing] = useState(false);
  const [closeError, setCloseError] = useState<string | null>(null);
  const { settings, saveSettings } = useAppSettings();

  const tabs: { id: Tab; label: string; icon: LucideIcon }[] = [
    { id: "dashboard", label: "Главная", icon: LayoutDashboard },
    { id: "sessions", label: "Сессии", icon: Clock3 },
    { id: "groups", label: "Группы", icon: Layers3 },
    { id: "settings", label: "Настройки", icon: Settings2 },
    { id: "about", label: "О приложении", icon: Info },
  ];

  useEffect(() => {
    if (!isTauri()) return;

    let unlisten: (() => void) | undefined;
    let disposed = false;
    listen("window-close-requested", () => {
      setClosing(false);
      setRememberCloseChoice(true);
      setCloseError(null);
      setCloseDialogOpen(true);
    })
      .then((stopListening) => {
        if (disposed) stopListening();
        else unlisten = stopListening;
      })
      .catch((error: unknown) => {
        console.error("Не удалось подписаться на запрос закрытия окна:", error);
      });

    return () => {
      disposed = true;
      unlisten?.();
    };
  }, []);

  async function handleCloseChoice(behavior: CloseBehavior) {
    if (closing) return;

    setClosing(true);
    setCloseError(null);
    try {
      if (rememberCloseChoice) {
        if (!settings) {
          throw new Error("Настройки ещё не загружены. Повторите попытку или отключите запоминание выбора.");
        }
        await saveSettings({ ...settings, closeBehavior: behavior });
      }

      if (behavior === "minimizeToTray") {
        await invoke("hide_main_window");
        setCloseDialogOpen(false);
        setClosing(false);
      } else {
        await invoke("exit_app");
      }
    } catch (error) {
      setCloseError(error instanceof Error ? error.message : "Не удалось выполнить выбранное действие.");
      setClosing(false);
    }
  }

  return (
    <>
      <div className="app-shell flex bg-background text-foreground">
        <aside className="app-sidebar flex w-64 shrink-0 flex-col border-r px-4 py-6">
          <div className="app-sidebar-main">
            <div className="mb-9 flex items-center gap-3 px-2">
              <div className="app-brand-mark flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl text-primary-foreground">
                <Timer className="h-5 w-5" />
              </div>
              <div className="app-brand-copy min-w-0">
                <p className="truncate text-base font-semibold tracking-tight">TimeTracker</p>
                <p className="mt-0.5 text-[10px] font-semibold uppercase tracking-[0.18em] text-muted-foreground">
                  Личное время
                </p>
              </div>
            </div>

            <nav className="app-nav flex flex-1 flex-col gap-1" aria-label="Основная навигация">
              <p className="app-sidebar-caption mb-2 px-3 text-[10px] font-semibold uppercase tracking-[0.18em] text-muted-foreground">
                Рабочее пространство
              </p>
              {tabs.map((item) => (
                <button
                  key={item.id}
                  onClick={() => { select(undefined); setTab(item.id); }}
                  aria-current={tab === item.id ? "page" : undefined}
                  aria-label={item.label}
                  title={item.label}
                  className="app-nav-item flex w-full items-center gap-3 rounded-xl px-3 py-2.5 text-left text-sm font-medium"
                >
                  <item.icon className="h-[18px] w-[18px] shrink-0" />
                  <span className="app-nav-label">{item.label}</span>
                </button>
              ))}
            </nav>
          </div>

          <div className="app-sidebar-bottom mt-auto border-t border-border/70 pt-5">
            <p className="app-sidebar-caption mt-5 px-1 text-[11px] leading-relaxed text-muted-foreground">
              Все данные остаются на этом устройстве
            </p>
          </div>
        </aside>

        <main className="min-w-0 flex-1">
          <header className="app-topbar sticky top-0 z-10 flex min-h-16 items-center justify-between border-b px-8">
            <div>
              <p className="text-xs font-medium uppercase tracking-[0.16em] text-muted-foreground">
                TimeTracker
              </p>
              <p className="mt-0.5 text-sm font-medium">
                {tabs.find((item) => item.id === tab)?.label}
              </p>
            </div>
            <Focus open={open} />
          </header>

          <div className="app-page-content">
            <NewApplications
              openGroups={() => { select(undefined); setTab("groups"); }}
              onAssigned={() => setApplicationsRevision((value) => value + 1)}
            />
            {tab === "groups" && <GroupsPage applicationsRevision={applicationsRevision} />}
            {tab === "dashboard" && <DashboardPage applicationsRevision={applicationsRevision} open={open} />}
            {tab === "sessions" && <SessionsPage key={JSON.stringify(selection)} applicationsRevision={applicationsRevision} selection={selection} />}
            {tab === "settings" && <SettingsPage />}
            {tab === "about" && <AboutPage />}
          </div>
        </main>
      </div>

      <Dialog open={closeDialogOpen} onOpenChange={setCloseDialogOpen}>
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <DialogTitle>Закрыть TimeTracker?</DialogTitle>
            <DialogDescription>
              Выберите, свернуть приложение в трей или завершить его работу.
            </DialogDescription>
          </DialogHeader>
          <label className="flex items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={rememberCloseChoice}
              onChange={(event) => setRememberCloseChoice(event.target.checked)}
              className="size-4 accent-primary"
            />
            Запомнить мой выбор на этом устройстве
          </label>
          {closeError && <p role="alert" className="text-sm text-destructive">{closeError}</p>}
          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              disabled={closing}
              onClick={() => void handleCloseChoice("minimizeToTray")}
            >
              Свернуть в трей
            </Button>
            <Button
              type="button"
              disabled={closing}
              onClick={() => void handleCloseChoice("exit")}
            >
              Выйти
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}

export default function App() {
  return (
    <SettingsProvider>
      <AppShell />
    </SettingsProvider>
  );
}