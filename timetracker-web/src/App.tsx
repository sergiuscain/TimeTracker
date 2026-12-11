import { useState } from "react";
import { GroupsPage } from "@/pages/GroupsPage";
import { DashboardPage } from "./pages/DashboardPage";
import { SessionsPage } from "./pages/SessionsPage";
import { AboutPage } from "./pages/AboutPage";
import { ThemeProvider, useTheme } from "@/components/theme-provider";
import { Palette } from "lucide-react";
import { THEMES } from "@/components/themes";

type Tab = "dashboard" | "sessions" | "groups" | "about";

function ThemeSwitcher() {
  const { theme, setTheme } = useTheme();

  return (
    <div className="flex items-center gap-2">
      <Palette className="h-4 w-4 text-muted-foreground" />
      <select
        value={theme}
        onChange={(e) => setTheme(e.target.value as typeof theme)}
        className="h-8 rounded-md border border-border bg-card px-2 text-sm text-foreground cursor-pointer"
      >
        {THEMES.map((t) => (
          <option key={t.id} value={t.id}>
            {t.label}
          </option>
        ))}
      </select>
    </div>
  );
}

function AppShell() {
  const [tab, setTab] = useState<Tab>("groups");

  const tabs: { id: Tab; label: string }[] = [
    { id: "dashboard", label: "Главная" },
    { id: "sessions", label: "Сессии" },
    { id: "groups", label: "Группы" },
    { id: "about", label: "О приложении" },
  ];

  return (
    <div className="min-h-screen bg-background text-foreground">
      <header className="bg-card border-b border-border">
        <div className="max-w-6xl mx-auto px-8 flex items-center justify-between">
          <div className="flex gap-1">
            {tabs.map((t) => (
              <button
                key={t.id}
                onClick={() => setTab(t.id)}
                className={`px-4 py-3 text-sm font-medium border-b-2 transition-colors ${
                  tab === t.id
                    ? "border-primary text-foreground"
                    : "border-transparent text-muted-foreground hover:text-foreground"
                }`}
              >
                {t.label}
              </button>
            ))}
          </div>
          <ThemeSwitcher />
        </div>
      </header>

      <main>
        {tab === "groups" && <GroupsPage />}
        {tab === "dashboard" && <DashboardPage />}
        {tab === "sessions" && <SessionsPage />}
        {tab === "about" && <AboutPage />}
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