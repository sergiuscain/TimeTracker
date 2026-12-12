import { Backups } from "@/components/Backups";
import { type FormEvent, useCallback, useState } from "react";
import { THEMES } from "@/components/themes";
import { useAppSettings } from "@/components/settings-context";
import type { AppSettings, CloseBehavior } from "@/api/types";
import { AutoStartToggle } from "@/components/AutoStartToggle";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";

export function SettingsPage() {
    const { settings, loading, error, saveSettings } = useAppSettings();
    const [draft, setDraft] = useState<AppSettings | null>(null);
    const [saving, setSaving] = useState(false);
    const [saveError, setSaveError] = useState<string | null>(null);
    const [saved, setSaved] = useState(false);

    const updateAutostart = useCallback(async (enabled: boolean) => {
        if (!settings) {
            throw new Error("Настройки ещё не загружены.");
        }

        const currentSettings = settings;
        setDraft((current) => ({ ...(current ?? currentSettings), launchAtStartup: enabled }));
        setSaved(false);
        await saveSettings({ ...currentSettings, launchAtStartup: enabled });
    }, [settings, saveSettings]);

    if (loading && !settings) {
        return <div className="mx-auto max-w-4xl p-8 text-muted-foreground">Загрузка настроек…</div>;
    }

    if (!settings) {
        return (
            <div className="mx-auto max-w-4xl space-y-4 p-8">
                <h1 className="text-2xl font-semibold">Настройки</h1>
                <p role="alert" className="text-sm text-destructive">
                    Не удалось загрузить конфигурацию: {error ?? "неизвестная ошибка"}
                </p>
            </div>
        );
    }

    const currentSettings = settings;
    const values = draft ?? currentSettings;

    function updateDraft(patch: Partial<AppSettings>) {
        setDraft((current) => ({ ...(current ?? currentSettings), ...patch }));
        setSaved(false);
        setSaveError(null);
    }

    async function handleSave(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        setSaving(true);
        setSaved(false);
        setSaveError(null);

        try {
            await saveSettings(values);
            setDraft(null);
            setSaved(true);
        } catch (saveError) {
            setSaveError(saveError instanceof Error ? saveError.message : "Не удалось сохранить настройки.");
        } finally {
            setSaving(false);
        }
    }

    return (
        <div className="mx-auto max-w-4xl space-y-6 p-8">
            <div>
                <h1 className="text-2xl font-semibold">Настройки</h1>
                <p className="mt-1 text-sm text-muted-foreground">
                    Настройки хранятся на этом устройстве в AppData\Roaming\TimeTracker\config.json.
                </p>
            </div>

            {error && (
                <p role="alert" className="text-sm text-destructive">
                    Не удалось синхронизировать настройки: {error}
                </p>
            )}

            <form className="space-y-5" onSubmit={handleSave}>
                <Card>
                    <CardHeader>
                        <CardTitle>Оформление</CardTitle>
                        <CardDescription>Тема применяется сразу после сохранения.</CardDescription>
                    </CardHeader>
                    <CardContent>
                        <label className="block space-y-2 text-sm font-medium" htmlFor="theme">
                            Тема приложения
                            <select
                                id="theme"
                                value={values.theme}
                                onChange={(event) => updateDraft({ theme: event.target.value as AppSettings["theme"] })}
                                className="theme-select h-10 w-full cursor-pointer rounded-lg px-3 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
                            >
                                {THEMES.map((theme) => (
                                    <option key={theme.id} value={theme.id}>{theme.label}</option>
                                ))}
                            </select>
                        </label>
                    </CardContent>
                </Card>

                <Card>
                    <CardHeader>
                        <CardTitle>При закрытии окна</CardTitle>
                        <CardDescription>
                            При первом закрытии приложение предложит выбрать действие и запомнит его. Выбор можно поменять здесь.
                        </CardDescription>
                    </CardHeader>
                    <CardContent>
                        <label className="block space-y-2 text-sm font-medium" htmlFor="close-behavior">
                            Действие при закрытии
                            <select
                                id="close-behavior"
                                value={values.closeBehavior ?? "ask"}
                                onChange={(event) =>
                                    updateDraft({
                                        closeBehavior: event.target.value === "ask"
                                            ? null
                                            : event.target.value as CloseBehavior,
                                    })
                                }
                                className="theme-select h-10 w-full cursor-pointer rounded-lg px-3 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
                            >
                                <option value="ask">Спросить при закрытии</option>
                                <option value="minimizeToTray">Свернуть в трей</option>
                                <option value="exit">Выйти из приложения</option>
                            </select>
                        </label>
                    </CardContent>
                </Card>

                <Card>
                    <CardHeader>
                        <CardTitle>Отслеживание</CardTitle>
                        <CardDescription>
                            Эти параметры применяются без перезапуска приложения.
                        </CardDescription>
                    </CardHeader>
                    <CardContent className="grid gap-4 sm:grid-cols-2">
                        <label className="space-y-2 text-sm font-medium sm:col-span-2">Браузеры
                            <select className="theme-select h-10 w-full rounded-lg px-3" value={values.browserFallback ? "browser" : "sites"}
                                onChange={e => updateDraft({ browserFallback: e.target.value === "browser" })}>
                                <option value="sites">Только выбранные сайты</option>
                                <option value="browser">Остальное время — выбранному браузеру без адреса</option>
                            </select>
                            <span className="block text-xs text-muted-foreground">Во втором режиме добавьте сам браузер в группу. Правило сайта всегда важнее.</span>
                        </label>
                        <label className="space-y-2 text-sm font-medium" htmlFor="grace-period">
                            Пауза перед завершением сессии, секунд
                            <Input
                                id="grace-period"
                                type="number"
                                min={0}
                                max={3600}
                                value={values.gracePeriodSeconds}
                                onChange={(event) => updateDraft({ gracePeriodSeconds: Number(event.target.value) })}
                            />
                            <span className="block text-xs font-normal text-muted-foreground">
                                Допустимо от 0 до 3600 секунд.
                            </span>
                        </label>
                        <label className="space-y-2 text-sm font-medium" htmlFor="min-session">
                            Минимальная длительность сессии, секунд
                            <Input
                                id="min-session"
                                type="number"
                                min={0}
                                max={3600}
                                value={values.minActiveSessionDurationSeconds}
                                onChange={(event) =>
                                    updateDraft({ minActiveSessionDurationSeconds: Number(event.target.value) })
                                }
                            />
                            <span className="block text-xs font-normal text-muted-foreground">
                                Сессии короче этого значения не сохраняются.
                            </span>
                        </label>
                    </CardContent>
                </Card>

                <Card>
                    <CardHeader>
                        <CardTitle>База данных</CardTitle>
                        <CardDescription>
                            Путь к локальной базе SQLite. Изменение вступит в силу после перезапуска приложения.
                        </CardDescription>
                    </CardHeader>
                    <CardContent>
                        <label className="block space-y-2 text-sm font-medium" htmlFor="connection-string">
                            Строка подключения
                            <Input
                                id="connection-string"
                                required
                                maxLength={1024}
                                value={values.connectionString}
                                onChange={(event) => updateDraft({ connectionString: event.target.value })}
                            />
                        </label>
                    </CardContent>
                </Card>

                <Card>
                    <CardHeader>
                        <CardTitle>Запуск Windows</CardTitle>
                        <CardDescription>
                            Автоматически запускать TimeTracker при входе в Windows.
                        </CardDescription>
                    </CardHeader>
                    <CardContent>
                        <AutoStartToggle
                            configuredEnabled={values.launchAtStartup}
                            onConfigurationChange={updateAutostart}
                        />
                    </CardContent>
                </Card>

                {saveError && <p role="alert" className="text-sm text-destructive">{saveError}</p>}
                {saved && <p role="status" className="text-sm text-primary">Настройки сохранены.</p>}

                <Button type="submit" disabled={saving}>
                    {saving ? "Сохранение…" : "Сохранить настройки"}
                </Button>
            </form>
            <Backups />
        </div>
    );
}
