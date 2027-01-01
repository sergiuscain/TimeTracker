import { invoke, isTauri } from "@tauri-apps/api/core";
import { api } from "./client";
import type {
    AppSettings,
    AppSettingsResponse,
    Group,
    GroupTask,
    RunningProcess,
    Session,
    StatsResult,
} from "./types";

export const settingsApi = {
    get: () => isTauri()
        ? invoke<AppSettingsResponse>("get_app_settings")
        : api.get<AppSettingsResponse>("/settings"),
    update: async (settings: Partial<AppSettings>) => {
        if (isTauri()) return invoke<AppSettingsResponse>("save_app_settings", { settings });
        const current = await api.get<AppSettingsResponse>("/settings");
        return api.put<AppSettingsResponse>("/settings", { ...current, theme: current.theme ?? "slate", ...settings });
    },
};

export const groupsApi = {
    getAll: (signal?: AbortSignal) => api.get<Group[]>("/groups", signal),
    create: (name: string, color: string) =>
        api.post<Group>("/groups", { name, color }),
    update: (id: string, name: string, color: string) =>
        api.put<void>(`/groups/${id}`, { name, color }),
    delete: (id: string) => api.delete<void>(`/groups/${id}`),
    addTask: (groupId: string, processName: string, displayName: string) =>
        api.post<GroupTask>(`/groups/${groupId}/tasks`, { processName, displayName }),
    removeTask: (groupId: string, taskId: string) =>
        api.delete<void>(`/groups/${groupId}/tasks/${taskId}`),
};

export const processesApi = {
    getRunning: () => api.get<RunningProcess[]>("/processes/running"),
    getAll: (signal?: AbortSignal) => api.get<RunningProcess[]>("/processes/all", signal),
};

export const sessionsApi = {
    getActive: () => api.get<Session[]>("/sessions/active"),
    getRange: (from: string, to: string, signal?: AbortSignal) =>
        api.get<Session[]>(`/sessions?from=${from}&to=${to}`, signal),
    assignGroup: (id: string, groupId: string | null) =>
        api.put<void>(`/sessions/${id}/group`, { groupId }),
    end: (id: string) => api.post<void>(`/sessions/${id}/end`, {}),
    remove: (id: string) => api.delete<void>(`/sessions/${id}`),
};

export const statsApi = {
    get: (period: string, offset: number) =>
        api.get<StatsResult>(`/stats?period=${period}&offset=${offset}`),
};
