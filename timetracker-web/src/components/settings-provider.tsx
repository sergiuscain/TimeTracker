import { useCallback, useEffect, useState } from "react";
import { invoke, isTauri } from "@tauri-apps/api/core";
import { settingsApi } from "@/api/endpoints";
import type { AppSettings, AppSettingsResponse } from "@/api/types";
import { cacheStartupTheme, THEMES, type ThemeName } from "@/components/themes";
import { SettingsContext } from "@/components/settings-context";

function isThemeName(value: string | null): value is ThemeName {
    return THEMES.some((theme) => theme.id === value);
}

function getLegacyTheme(): ThemeName | null {
    try {
        const theme = localStorage.getItem("app-color-theme");
        return isThemeName(theme) ? theme : null;
    } catch {
        return null;
    }
}

function normalizeSettings(response: AppSettingsResponse, theme: ThemeName): AppSettings {
    return { ...response, theme };
}

export function SettingsProvider({ children }: { children: React.ReactNode }) {
    const [settings, setSettings] = useState<AppSettings | null>(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);

    useEffect(() => {
        let mounted = true;

        async function loadSettings() {
            try {
                const response = await settingsApi.get();
                const theme = isThemeName(response.theme)
                    ? response.theme
                    : getLegacyTheme() ?? "slate";
                let launchAtStartup = response.launchAtStartup;
                if (isTauri()) {
                    try {
                        launchAtStartup = await invoke<boolean>("plugin:autostart|is_enabled");
                    } catch (autostartError) {
                        console.error("Не удалось синхронизировать состояние автозапуска:", autostartError);
                        if (mounted) {
                            setError(
                                autostartError instanceof Error
                                    ? autostartError.message
                                    : "Не удалось проверить автозапуск.",
                            );
                        }
                    }
                }

                const normalized = normalizeSettings(
                    { ...response, launchAtStartup },
                    theme,
                );

                if (!mounted) return;
                setSettings(normalized);

                const changes: Partial<AppSettings> = {};
                if (response.theme !== theme) changes.theme = theme;
                if (response.launchAtStartup !== launchAtStartup) changes.launchAtStartup = launchAtStartup;
                if (Object.keys(changes).length) {
                    try {
                        const saved = await settingsApi.update(changes);
                        if (mounted) setSettings(normalizeSettings(saved, isThemeName(saved.theme) ? saved.theme : theme));
                    } catch (saveError) {
                        if (mounted) {
                            setError(
                                saveError instanceof Error
                                    ? `Не удалось сохранить локальные настройки: ${saveError.message}`
                                    : "Не удалось сохранить локальные настройки.",
                            );
                        }
                        return;
                    }
                }

                localStorage.removeItem("app-color-theme");
            } catch (loadError) {
                if (mounted) {
                    setError(
                        loadError instanceof Error
                            ? loadError.message
                            : "Не удалось загрузить настройки.",
                    );
                }
            } finally {
                if (mounted) setLoading(false);
            }
        }

        void loadSettings();
        return () => {
            mounted = false;
        };
    }, []);

    const theme = settings?.theme;
    useEffect(() => {
        if (theme) {
            document.documentElement.setAttribute("data-theme", theme);
            cacheStartupTheme(theme);
        }
    }, [theme]);

    const saveSettings = useCallback(async (nextSettings: Partial<AppSettings>) => {
        const response = await settingsApi.update(nextSettings);
        const theme = isThemeName(response.theme) ? response.theme : getLegacyTheme() ?? "slate";
        setSettings(normalizeSettings(response, theme));
        setError(null);
        localStorage.removeItem("app-color-theme");
    }, []);

    return (
        <SettingsContext.Provider value={{ settings, loading, error, saveSettings }}>
            {children}
        </SettingsContext.Provider>
    );
}
