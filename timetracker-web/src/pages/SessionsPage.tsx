import type { Selection } from "@/components/Focus";
import { useCallback, useEffect, useRef, useState } from "react";
import { groupsApi, sessionsApi } from "@/api/endpoints";
import type { Group, Session } from "@/api/types";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";

function formatDateTime(iso: string): string {
    const utcString = iso.endsWith("Z") || iso.includes("+") ? iso : iso + "Z";
    return new Date(utcString).toLocaleString("ru-RU", {
        day: "2-digit",
        month: "2-digit",
        year: "numeric",
        hour: "2-digit",
        minute: "2-digit",
    });
}

function formatDuration(seconds: number): string {
    const h = Math.floor(seconds / 3600);
    const m = Math.floor((seconds % 3600) / 60);
    const s = seconds % 60;
    if (h > 0) return `${h}ч ${m}м`;
    if (m > 0) return `${m}м ${s}с`;
    return `${s}с`;
}

function findGroupForResource(name: string, source: Group[]) {
    return source.filter(g => !g.isDeleted).flatMap(group => group.tasks
        .filter(t => t.isEnabled && (t.processName === name || (name.startsWith("website:") &&
            t.processName.startsWith("website:") && name.endsWith("." + t.processName.slice(8)))))
        .map(task => ({ group, task }))).sort((a,b) => b.task.processName.length - a.task.processName.length)[0];
}

export function SessionsPage({ selection, applicationsRevision }: { selection?: Selection; applicationsRevision: number }) {
    const [sessions, setSessions] = useState<Session[]>([]);
    const [groups, setGroups] = useState<Group[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const request = useRef<AbortController | null>(null);

    const load = useCallback(async () => {
        request.current?.abort();
        const controller = new AbortController();
        request.current = controller;
        const { signal } = controller;
        setLoading(true);
        setError(null);
        try {
            const now = selection ? new Date(selection.day + "T00:00:00") : new Date();
            const from = new Date(now);
            if (selection) now.setDate(now.getDate() + 1);
            else from.setDate(from.getDate() - 30);
            const [ss, gs] = await Promise.all([
                sessionsApi.getRange(from.toISOString(), now.toISOString(), signal),
                groupsApi.getAll(signal),
            ]);
            if (signal.aborted) return;
            setSessions(selection ? ss.filter(row => {
                const stamp = Date.parse(row.startedAt.endsWith("Z") ? row.startedAt : row.startedAt + "Z");
                return stamp >= from.getTime() && stamp < now.getTime() &&
                    selection.groups.includes(findGroupForResource(row.processName, gs)?.group.id ?? "") &&
                    (!selection.resource || row.processName === selection.resource);
            }) : ss);
            setGroups(gs);
        } catch (e) {
            if (!signal.aborted) setError(e instanceof Error ? e.message : "Ошибка загрузки");
        } finally {
            if (!signal.aborted) setLoading(false);
        }
    }, [selection]);

    useEffect(() => {
        void load();
        return () => request.current?.abort();
    }, [applicationsRevision, load]);

    async function handleDelete(id: string) {
        if (!confirm("Удалить эту сессию?")) return;
        try {
            await sessionsApi.remove(id);
            setSessions((prev) => prev.filter((s) => s.id !== id));
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка удаления");
        }
    }

    if (loading) {
        return <div className="p-8 text-muted-foreground">Загрузка...</div>;
    }

    return (
        <div className="p-8 max-w-6xl mx-auto space-y-6">
            <div className="flex items-center justify-between">
                <h1 className="text-2xl font-semibold">Сессии · {selection ? selection.day : "30 дней"}</h1>
                <Button variant="outline" size="sm" onClick={load}>
                    Обновить
                </Button>
            </div>

            {error && (
                <div className="p-3 rounded-md bg-red-50 text-red-700 text-sm">{error}</div>
            )}

            <Card>
                <CardHeader>
                    <CardTitle className="text-base">
                        Всего: {sessions.length} сессий
                    </CardTitle>
                </CardHeader>
                <CardContent>
                    {sessions.length === 0 ? (
                        <p className="text-sm text-muted-foreground">Сессий за период нет</p>
                    ) : (
                        <div className="space-y-1">
                            {sessions.map((s) => {
                                const rule = findGroupForResource(s.processName, groups);
                                const group = rule?.group;
                                return (
                                    <div
                                        key={s.id}
                                        className={`flex items-center gap-4 px-3 py-2 rounded ${s.isActive ? "bg-accent text-accent-foreground" : "hover:bg-muted"
                                            }`}
                                    >
                                        <span
                                            className="w-3 h-3 rounded-full shrink-0"
                                            style={{ backgroundColor: group?.color ?? "#888" }}
                                        />
                                        <div className="flex-1 min-w-0">
                                            <div className="text-sm font-medium truncate">
                                                {group?.name ?? "Без группы"}
                                            </div>
                                            <div className="text-xs text-muted-foreground">
                                                {s.processName.replace(/^website:/, "")} {rule && `· правило: ${rule.task.processName.replace(/^website:/, "")}`}
                                            </div>
                                            <div className="text-xs text-muted-foreground">
                                                {formatDateTime(s.startedAt)} —{" "}
                                                {s.endedAt ? formatDateTime(s.endedAt) : formatDateTime(s.lastHeartbeatAt)}
                                            </div>
                                        </div>
                                        <span className="text-sm font-medium tabular-nums">
                                            {formatDuration(s.accumulatedSeconds)}
                                        </span>
                                        {s.isActive && (
                                            <span className="text-xs bg-primary text-primary-foreground px-2 py-0.5 rounded-full">
                                                открыта
                                            </span>
                                        )}
                                        <Button
                                            size="icon"
                                            variant="ghost"
                                            onClick={() => handleDelete(s.id)}
                                            disabled={s.isActive}
                                            title={s.isActive ? "Нельзя удалить активную" : "Удалить"}
                                        >
                                            <span className="text-red-500 text-lg leading-none">×</span>
                                        </Button>
                                    </div>
                                );
                            })}
                        </div>
                    )}
                </CardContent>
            </Card>
        </div>
    );
}
