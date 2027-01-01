import type { Selection } from "@/components/Focus";
import { useCallback, useEffect, useRef, useState } from "react";
import { groupsApi, sessionsApi } from "@/api/endpoints";
import type { Group, Session } from "@/api/types";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { CalendarDays, Clock3, History, RefreshCw, Square, Trash2 } from "lucide-react";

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

function resourceLabel(name: string) {
    return name.replace(/^website:/, "");
}

function matchesFilter(row: Session, selection: Selection) {
    return selection.groups.includes(row.groupId ?? null) &&
        (!selection.resource || row.processName === selection.resource);
}

export function SessionsPage({ selection, applicationsRevision }: { selection?: Selection; applicationsRevision: number }) {
    const [sessions, setSessions] = useState<Session[]>([]);
    const [groups, setGroups] = useState<Group[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [assignment, setAssignment] = useState<{ session: Session; groupId: string }>();
    const [busy, setBusy] = useState(false);
    const [notice, setNotice] = useState<string>();
    const [assignmentError, setAssignmentError] = useState<string>();
    const [showAllForDay, setShowAllForDay] = useState(false);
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
            const rows = selection ? ss.filter(row => {
                const stamp = Date.parse(row.startedAt.endsWith("Z") ? row.startedAt : row.startedAt + "Z");
                return stamp >= from.getTime() && stamp < now.getTime();
            }) : ss;
            setSessions(rows);
            setGroups(gs);
            return rows;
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

    async function saveAssignment() {
        if (!assignment) return;
        setBusy(true);
        setAssignmentError(undefined);
        try {
            await sessionsApi.assignGroup(assignment.session.id, assignment.groupId || null);
            setAssignment(undefined);
            const rows = await load();
            const updated = rows?.find(row => row.id === assignment.session.id);
            const leftFilter = selection && !showAllForDay && updated && !matchesFilter(updated, selection);
            if (leftFilter) setShowAllForDay(true);
            const message = assignment.groupId ? "Группа назначена этой сессии." : "Сессия снова распределяется по правилам.";
            setNotice(leftFilter ? `${message} Фильтр снят, чтобы сессия осталась видимой.` : message);
        } catch (e) {
            setAssignmentError(e instanceof Error ? e.message : "Не удалось назначить группу");
        } finally {
            setBusy(false);
        }
    }

    async function handleEnd(id: string) {
        setBusy(true);
        setError(null);
        setNotice(undefined);
        try {
            await sessionsApi.end(id);
            await load();
            setNotice("Сессия завершена. При следующем учёте начнётся новая.");
        } catch (e) {
            setError(e instanceof Error ? e.message : "Не удалось завершить сессию");
        } finally {
            setBusy(false);
        }
    }

    async function handleDelete(id: string) {
        if (!confirm("Удалить эту сессию?")) return;
        setBusy(true);
        setError(null);
        setNotice(undefined);
        try {
            await sessionsApi.remove(id);
            setSessions((prev) => prev.filter((s) => s.id !== id));
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка удаления");
        } finally {
            setBusy(false);
        }
    }

    if (loading) {
        return <div className="mx-auto max-w-6xl px-4 py-6 text-sm text-muted-foreground sm:px-6 sm:py-8">Загрузка...</div>;
    }

    const filter = showAllForDay ? undefined : selection;
    const visibleSessions = filter ? sessions.filter(row => matchesFilter(row, filter)) : sessions;
    const filterGroups = filter && groups.filter(group => filter.groups.includes(group.id)).map(group => group.name).join(", ");

    return (
        <div className="mx-auto max-w-6xl space-y-6 px-4 py-6 sm:px-6 sm:py-8">
            <header className="flex flex-wrap items-end justify-between gap-5">
                <div className="min-w-0 space-y-2">
                    <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.16em] text-muted-foreground">
                        <History className="size-4" aria-hidden="true" />
                        История активности
                    </div>
                    <h1 className="text-3xl font-semibold tracking-tight sm:text-4xl">Сессии</h1>
                    <p className="flex flex-wrap items-center gap-2 text-sm text-muted-foreground">
                        <CalendarDays className="size-4 shrink-0" aria-hidden="true" />
                        <span>Период: {selection ? selection.day : "30 дней"}</span>
                    </p>
                    {filter && <p className="break-words text-sm text-muted-foreground [overflow-wrap:anywhere]">
                        {filter.groups.includes(null) ? "Без группы" : filterGroups || "Выбранные группы"}
                        {filter.resource && ` · ${resourceLabel(filter.resource)}`}
                    </p>}
                </div>
                <div className="flex flex-wrap gap-2">
                    {selection && <Button variant="outline" size="sm" className="h-9 rounded-lg px-3" disabled={busy}
                        onClick={() => { setNotice(undefined); setShowAllForDay(!showAllForDay); }}>
                        {showAllForDay ? "Вернуть фильтр" : "Показать весь день"}
                    </Button>}
                    <Button variant="outline" size="sm" className="h-9 gap-2 rounded-lg px-3" disabled={busy} onClick={() => { setNotice(undefined); void load(); }}>
                        <RefreshCw className="size-4" aria-hidden="true" />
                        Обновить
                    </Button>
                </div>
            </header>

            {notice && <p role="status" className="text-sm text-muted-foreground">{notice}</p>}

            {error && (
                <div role="alert" className="rounded-xl border border-destructive/30 bg-destructive/10 px-4 py-3 text-sm text-destructive">{error}</div>
            )}

            <Card className="gap-0 rounded-2xl border border-border py-0 ring-0">
                <CardHeader className="flex flex-wrap items-center justify-between gap-3 border-b border-border px-4 py-4 sm:px-6 sm:py-5">
                    <div className="space-y-1">
                        <CardTitle className="text-base font-semibold">История сессий</CardTitle>
                        <p className="text-sm text-muted-foreground">Приложения и сайты за выбранный период</p>
                    </div>
                    <span className="rounded-full border border-border bg-muted/60 px-3 py-1 text-xs font-medium text-muted-foreground">
                        Всего: {visibleSessions.length} сессий
                    </span>
                </CardHeader>
                <CardContent className="px-4 py-4 sm:px-6 sm:py-5">
                    {visibleSessions.length === 0 ? (
                        <div className="flex flex-col items-center gap-3 rounded-xl border border-dashed border-border bg-muted/30 px-4 py-12 text-center">
                            <span className="flex size-11 items-center justify-center rounded-xl bg-muted text-muted-foreground">
                                <History className="size-5" aria-hidden="true" />
                            </span>
                            <p className="text-sm text-muted-foreground">{filter ? "Нет сессий по этому фильтру" : "Сессий за период нет"}</p>
                        </div>
                    ) : (
                        <div className="space-y-2">
                            {visibleSessions.map((s) => {
                                const group = groups.find(g => g.id === s.groupId);
                                const manualGroupId = s.assignedGroupId === s.groupId ? s.assignedGroupId : null;
                                return (
                                    <div
                                        key={s.id}
                                        className={`flex min-w-0 flex-col gap-4 rounded-xl border px-4 py-4 transition-colors min-[1100px]:flex-row min-[1100px]:items-center min-[1100px]:justify-between ${s.isActive ? "border-primary/30 bg-accent/40" : "border-border bg-background/40 hover:bg-muted/50"}`}
                                    >
                                        <div className="flex min-w-0 flex-1 items-start gap-3">
                                            <span
                                                className="mt-1.5 size-2.5 shrink-0 rounded-full bg-muted-foreground"
                                                style={{ backgroundColor: group?.color }}
                                                aria-hidden="true"
                                            />
                                            <div className="min-w-0 space-y-1">
                                                <div className="break-words text-sm font-semibold">
                                                    {group?.name ?? "Без группы"}
                                                </div>
                                                <div className="break-words text-xs leading-relaxed text-muted-foreground [overflow-wrap:anywhere]">
                                                    {resourceLabel(s.processName)}
                                                    {manualGroupId ? " · назначена вручную" :
                                                        s.ruleProcessName && ` · правило «${resourceLabel(s.ruleProcessName)}»`}
                                                </div>
                                                <div className="flex items-start gap-1.5 text-xs leading-relaxed text-muted-foreground">
                                                    <CalendarDays className="mt-0.5 size-3.5 shrink-0" aria-hidden="true" />
                                                    <span>
                                                        {formatDateTime(s.startedAt)} —{" "}
                                                        {s.endedAt ? formatDateTime(s.endedAt) : formatDateTime(s.lastHeartbeatAt)}
                                                    </span>
                                                </div>
                                            </div>
                                        </div>
                                        <div className="flex flex-wrap items-center gap-3 pl-[22px] min-[1100px]:justify-end min-[1100px]:pl-0">
                                            <span className="inline-flex items-center gap-1.5 text-sm font-semibold tabular-nums">
                                                <Clock3 className="size-4 text-muted-foreground" aria-hidden="true" />
                                                {formatDuration(s.accumulatedSeconds)}
                                            </span>
                                            {s.isActive && (
                                                <span className="rounded-full bg-primary px-2.5 py-1 text-xs font-medium text-primary-foreground">
                                                    открыта
                                                </span>
                                            )}
                                            {s.canAssignGroup && (
                                                <Button size="sm" variant="outline" disabled={busy}
                                                    onClick={() => {
                                                        setAssignmentError(undefined);
                                                        setNotice(undefined);
                                                        setAssignment({ session: s, groupId: manualGroupId ?? "" });
                                                    }}>
                                                    {manualGroupId ? "Изменить группу" : "Назначить группу"}
                                                </Button>
                                            )}
                                            {s.isActive ? (
                                                <Button size="sm" variant="outline" disabled={busy} onClick={() => void handleEnd(s.id)}>
                                                    <Square className="size-3.5" aria-hidden="true" />
                                                    Завершить
                                                </Button>
                                            ) : (
                                                <Button
                                                    size="icon"
                                                    variant="ghost"
                                                    className="ml-auto size-9 text-muted-foreground hover:bg-destructive/10 hover:text-destructive min-[1100px]:ml-0"
                                                    onClick={() => void handleDelete(s.id)}
                                                    disabled={busy}
                                                    title="Удалить"
                                                    aria-label="Удалить сессию"
                                                >
                                                    <Trash2 className="size-4" aria-hidden="true" />
                                                </Button>
                                            )}
                                        </div>
                                    </div>
                                );
                            })}
                        </div>
                    )}
                </CardContent>
            </Card>

            <Dialog open={assignment !== undefined} onOpenChange={open => { if (!open && !busy) setAssignment(undefined); }}>
                <DialogContent showCloseButton={false}>
                    <DialogHeader>
                        <DialogTitle>Группа сессии</DialogTitle>
                        <DialogDescription className="[overflow-wrap:anywhere]">
                            {assignment && resourceLabel(assignment.session.processName)} · назначение действует только для этой сессии.
                        </DialogDescription>
                    </DialogHeader>
                    <div className="grid gap-1.5">
                        <label htmlFor="session-group">Группа</label>
                        <select id="session-group" className="theme-select h-10 w-full rounded-lg px-3" value={assignment?.groupId ?? ""}
                            disabled={busy}
                            onChange={event => {
                                const groupId = event.target.value;
                                setAssignment(current => current && { ...current, groupId });
                            }}>
                            <option value="">По правилам</option>
                            {groups.map(group => <option key={group.id} value={group.id}>{group.name}</option>)}
                        </select>
                    </div>
                    {groups.length === 0 && <p className="text-muted-foreground">Создайте группу на вкладке «Группы».</p>}
                    {assignmentError && <p role="alert" className="text-destructive">{assignmentError}</p>}
                    <DialogFooter>
                        <Button variant="outline" disabled={busy} onClick={() => setAssignment(undefined)}>Отмена</Button>
                        <Button disabled={busy || (groups.length === 0 && !assignment?.session.assignedGroupId)} onClick={() => void saveAssignment()}>
                            Сохранить
                        </Button>
                    </DialogFooter>
                </DialogContent>
            </Dialog>
        </div>
    );
}
