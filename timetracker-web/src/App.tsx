import { useState } from "react";
import { GroupsPage } from "@/pages/GroupsPage";
import { DashboardPage } from "./pages/DashboardPage";
import { SessionsPage } from "./pages/SessionsPage";
import { AboutPage } from "./pages/AboutPage";
import { ThemeProvider, useTheme } from "@/components/theme-provider";
import {
  Clock3,
  Info,
  Layers3,
  LayoutDashboard,
  Palette,
  Timer,
  type LucideIcon,
} from "lucide-react";
import { THEMES } from "@/components/themes";

type Tab = "dashboard" | "sessions" | "groups" | "about";

function ThemeSwitcher() {
  const { theme, setTheme } = useTheme();

  return (
    <label className="block">
      <span className="app-theme-label mb-2 flex items-center gap-2 text-xs font-medium text-muted-foreground">
        <Palette className="h-3.5 w-3.5" />
        Оформление
      </span>
      <select
        aria-label="Тема оформления"
        value={theme}
        onChange={(event) => setTheme(event.target.value as typeof theme)}
        className="theme-select h-9 w-full cursor-pointer rounded-lg px-2.5 text-sm outline-none transition-colors focus-visible:ring-2 focus-visible:ring-ring"
      >
        {THEMES.map((item) => (
          <option key={item.id} value={item.id}>
            {item.label}
          </option>
        ))}
      </select>
    </label>
  );
}

function AppShell() {
  const [tab, setTab] = useState<Tab>("dashboard");

  const tabs: { id: Tab; label: string; icon: LucideIcon }[] = [
    { id: "dashboard", label: "Главная", icon: LayoutDashboard },
    { id: "sessions", label: "Сессии", icon: Clock3 },
    { id: "groups", label: "Группы", icon: Layers3 },
    { id: "about", label: "О приложении", icon: Info },
  ];

  return (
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
            {tabs.map((t) => (
              <button
                key={t.id}
                onClick={() => setTab(t.id)}
                aria-current={tab === t.id ? "page" : undefined}
                aria-label={t.label}
                title={t.label}
                className="app-nav-item flex w-full items-center gap-3 rounded-xl px-3 py-2.5 text-left text-sm font-medium"
              >
                <t.icon className="h-[18px] w-[18px] shrink-0" />
                <span className="app-nav-label">{t.label}</span>
              </button>
            ))}
          </nav>
        </div>

        <div className="app-sidebar-bottom mt-auto border-t border-border/70 pt-5">
          <ThemeSwitcher />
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
          <div className="hidden items-center gap-2 rounded-full border border-border/80 bg-card/70 px-3 py-1.5 text-xs text-muted-foreground sm:flex">
            <span className="h-1.5 w-1.5 rounded-full bg-primary shadow-[0_0_10px_var(--primary)]" />
            Локальное приложение
          </div>
        </header>

        <div className="app-page-content">
          {tab === "groups" && <GroupsPage />}
          {tab === "dashboard" && <DashboardPage />}
          {tab === "sessions" && <SessionsPage />}
          {tab === "about" && <AboutPage />}
        </div>
      </main>
    </div>
  );
}

export default function App() {
  return (
    <ThemeProvider>
      <AppShell />
    </ThemeProvider>
  );
}