import { createContext, useContext } from "react";
import type { AppSettings } from "@/api/types";

type SettingsContextValue = {
    settings: AppSettings | null;
    loading: boolean;
    error: string | null;
    saveSettings: (settings: Partial<AppSettings>) => Promise<void>;
};

export const SettingsContext = createContext<SettingsContextValue | null>(null);

export function useAppSettings() {
    const context = useContext(SettingsContext);
    if (!context) {
        throw new Error("useAppSettings must be used within SettingsProvider.");
    }
    return context;
}
