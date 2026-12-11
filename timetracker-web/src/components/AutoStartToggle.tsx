import { useEffect, useState } from "react";
import { invoke, isTauri } from "@tauri-apps/api/core";
import { Button } from "@/components/ui/button";
import { Power } from "lucide-react";

type AutoStartToggleProps = {
    configuredEnabled: boolean;
    onConfigurationChange: (enabled: boolean) => Promise<void>;
};

export function AutoStartToggle({
    configuredEnabled,
    onConfigurationChange,
}: AutoStartToggleProps) {
    const runningInTauri = isTauri();
    const [enabled, setEnabled] = useState(false);
    const [loading, setLoading] = useState(runningInTauri);
    const [error, setError] = useState<string | null>(
        runningInTauri ? null : "Автозапуск доступен только в установленном приложении.",
    );

    useEffect(() => {
        if (!runningInTauri) return;

        let active = true;
        invoke<boolean>("plugin:autostart|is_enabled")
            .then(async (actualEnabled) => {
                if (!active) return;
                setEnabled(actualEnabled);
                if (actualEnabled !== configuredEnabled) {
                    try {
                        await onConfigurationChange(actualEnabled);
                    } catch (error) {
                        if (active) {
                            setError(error instanceof Error ? error.message : "Не удалось сохранить автозапуск в конфиг.");
                        }
                    }
                }
            })
            .catch((e) => {
                console.error("Failed to check autostart:", e);
                if (active) {
                    setError(e instanceof Error ? e.message : "Не удалось проверить автозапуск.");
                }
            })
            .finally(() => {
                if (active) setLoading(false);
            });

        return () => {
            active = false;
        };
    }, [configuredEnabled, onConfigurationChange, runningInTauri]);

    const toggle = async () => {
        setError(null);
        const nextEnabled = !enabled;
        try {
            if (nextEnabled) {
                await invoke("plugin:autostart|enable");
            } else {
                await invoke("plugin:autostart|disable");
            }
            setEnabled(nextEnabled);
            await onConfigurationChange(nextEnabled);
        } catch (e) {
            console.error("Ошибка переключения автозапуска:", e);
            setError(e instanceof Error ? e.message : "Не удалось изменить настройку автозапуска.");
        }
    };

    return (
        <div className="space-y-2">
            <Button
                type="button"
                variant={enabled ? "default" : "outline"}
                size="sm"
                onClick={toggle}
                disabled={loading || !runningInTauri}
            >
                <Power className="mr-2 h-4 w-4" />
                {loading ? "Проверка…" : enabled ? "Автозапуск: ВКЛ" : "Автозапуск: ВЫКЛ"}
            </Button>
            {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
        </div>
    );
}