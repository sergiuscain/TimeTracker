import { useEffect, useState } from "react";
import { invoke } from "@tauri-apps/api/core";
import { Button } from "@/components/ui/button";
import { Power } from "lucide-react";

export function AutoStartToggle() {
    const [enabled, setEnabled] = useState(false);
    const [loading, setLoading] = useState(true);

    useEffect(() => {
        invoke<boolean>("plugin:autostart|is_enabled")
            .then(setEnabled)
            .catch((e) => console.error("Failed to check autostart:", e))
            .finally(() => setLoading(false));
    }, []);

    const toggle = async () => {
        try {
            if (enabled) {
                await invoke("plugin:autostart|disable");
            } else {
                await invoke("plugin:autostart|enable");
            }
            setEnabled(!enabled);
        } catch (e) {
            console.error("Ошибка переключения автозапуска:", e);
        }
    };

    if (loading) return null;

    return (
        <Button
            variant={enabled ? "default" : "outline"}
            size="sm"
            onClick={toggle}
        >
            <Power className="h-4 w-4 mr-2" />
            {enabled ? "Автозапуск: ВКЛ" : "Автозапуск: ВЫКЛ"}
        </Button>
    );
}