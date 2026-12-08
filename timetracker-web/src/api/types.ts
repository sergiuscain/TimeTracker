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
    groups: GroupStat[];
    timeline: TimelinePoint[];
    processDisplayNames: Record<string, string>;
}