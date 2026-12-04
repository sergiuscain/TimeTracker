import { api } from "./client";
import type { Group, GroupTask, RunningProcess, Session, StatsResult } from "./types";

export const groupsApi = {
    getAll: () => api.get<Group[]>("/groups"),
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
    getAll: () => api.get<RunningProcess[]>("/processes/all"), // <-- Добавили этот метод
};

export const sessionsApi = {
    getActive: () => api.get<Session[]>("/sessions/active"),
    getRange: (from: string, to: string) =>
        api.get<Session[]>(`/sessions?from=${from}&to=${to}`),
    remove: (id: string) => api.delete<void>(`/sessions/${id}`),
};

export const statsApi = {
    get: (period: string, from?: string, to?: string) => {
        let url = `/stats?period=${period}`;
        if (from) url += `&from=${encodeURIComponent(from)}`;
        if (to) url += `&to=${encodeURIComponent(to)}`;
        return api.get<StatsResult>(url);
    },
};