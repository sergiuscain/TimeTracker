import type { ThemeName } from "@/components/themes";

export type CloseBehavior = "minimizeToTray" | "exit";

export interface AppSettings {
    connectionString: string;
    gracePeriodSeconds: number;
    minActiveSessionDurationSeconds: number;
    browserFallback: boolean;
    journalUntrackedDomains: boolean;
    launchAtStartup: boolean;
    theme: ThemeName;
    closeBehavior: CloseBehavior | null;
}

export type AppSettingsResponse = Omit<AppSettings, "theme"> & {
    theme: string | null;
};

export interface GroupTask {
    id: string;
    groupId: string;
    processName: string;
    displayName: string;
    isEnabled: boolean;
}

export interface Group {
    id: string;
    name: string;
    color: string;
    isDeleted: boolean;
    createdAt: string;
    tasks: GroupTask[];
}

export interface Session {
    id: string;
    processName: string;
    displayName: string | null;
    startedAt: string;
    endedAt: string | null;
    lastHeartbeatAt: string;
    accumulatedSeconds: number;
    isActive: boolean;
    assignedGroupId: string | null;
    groupId: string | null;
    ruleProcessName: string | null;
    canAssignGroup: boolean;
}

export interface RunningProcess {
    processName: string;
    displayName: string;
    startTimeUtc: string;
}

export interface GroupStat {
    groupId: string;
    name: string;
    color: string;
    totalSeconds: number;
    apps: Record<string, number>; // ProcessName -> Seconds
}

export interface TimelinePoint {
    date: string;
    secondsByGroup: Record<string, number>;
}

export interface StatsResult {
    from: string;
    groups: GroupStat[];
    timeline: TimelinePoint[];
    processDisplayNames: Record<string, string>;
    secondsByRule: Record<string, number>;
}
