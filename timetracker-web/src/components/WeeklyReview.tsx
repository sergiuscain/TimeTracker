import { useEffect, useMemo, useState } from "react";
import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { groupsApi, statsApi } from "@/api/endpoints";
import type { Group, StatsResult } from "@/api/types";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";

const GOALS_KEY = "timetracker.weekly-goals.v1";
type Goal = { mode: "minimum" | "maximum"; minutes: number };
type Goals = Record<string, Goal>;

function readGoals(): Goals {
    try {
        const value: unknown = JSON.parse(localStorage.getItem(GOALS_KEY) ?? "{}");
        if (!value || typeof value !== "object" || Array.isArray(value)) return {};
        return Object.fromEntries(Object.entries(value).filter(([, item]) => {
            if (!item || typeof item !== "object") return false;
            const goal = item as Goal;
            return (goal.mode === "minimum" || goal.mode === "maximum") && Number.isFinite(goal.minutes) && goal.minutes > 0 && goal.minutes <= 10080;
        }));
    } catch { return {}; }
}

function duration(seconds: number): string {
    const h = Math.floor(seconds / 3600);
    const m = Math.floor((seconds % 3600) / 60);
    const s = Math.floor(seconds % 60);

    if (h > 0) return `${h} ч ${m} мин`;
    if (m > 0) return `${m} мин ${s} с`;
    return `${s} с`;
}

function dateKey(date: Date) {
    return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
}

function weekDays(offset: number) {
    const now = new Date();
    const monday = new Date(now.getFullYear(), now.getMonth(), now.getDate());
    monday.setDate(monday.getDate() - ((monday.getDay() + 6) % 7) + offset * 7);
    return Array.from({ length: 7 }, (_, index) => {
        const date = new Date(monday);
        date.setDate(monday.getDate() + index);
        return { key: dateKey(date), label: date.toLocaleDateString("ru-RU", { weekday: "short", day: "numeric" }), future: dateKey(date) > dateKey(now) };
    });
}

export function WeeklyReview({ revision }: { revision: number }) {
    const [offset, setOffset] = useState(0);
    const [data, setData] = useState<StatsResult | null>(null);
    const [previous, setPrevious] = useState<StatsResult | null>(null);
    const [availableGroups, setAvailableGroups] = useState<Group[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [goals, setGoals] = useState<Goals>(readGoals);
    const [editing, setEditing] = useState<string | null>(null);
    const [mode, setMode] = useState<Goal["mode"]>("minimum");
    const [hours, setHours] = useState("");
    const [goalError, setGoalError] = useState<string | null>(null);
    const [selected, setSelected] = useState<string | null>(null);

    useEffect(() => {
        let current = true;
        setLoading(true); setError(null); setData(null); setPrevious(null);
        Promise.all([statsApi.get("Week", offset), statsApi.get("Week", offset - 1), groupsApi.getAll()])
            .then(([next, prior, allGroups]) => { if (current) { setData(next); setPrevious(prior); setAvailableGroups(allGroups.filter((group) => !group.isDeleted)); } })
            .catch((e) => { if (current) setError(e instanceof Error ? e.message : "Не удалось загрузить статистику"); })
            .finally(() => { if (current) setLoading(false); });
        return () => { current = false; };
    }, [offset, revision]);

    const groups = data?.groups ?? [];
    const goalGroups = availableGroups.map((group) => ({ groupId: group.id, name: group.name, color: group.color, totalSeconds: groups.find((item) => item.groupId === group.id)?.totalSeconds ?? 0 }));
    const selectedGroup = groups.find((group) => group.groupId === selected) ?? groups[0];
    const chart = useMemo(() => {
        const points = new Map((data?.timeline ?? []).map((point) => [point.date.slice(0, 10), point]));
        return weekDays(offset).map((day) => ({ ...day, seconds: day.future && offset === 0 ? null : points.get(day.key)?.secondsByGroup[selectedGroup?.groupId ?? ""] ?? 0 }));
    }, [data, offset, selectedGroup]);

    function saveGoal(id: string, goal: Goal | null) {
        const next = { ...goals };
        if (goal) next[id] = goal; else delete next[id];
        try {
            localStorage.setItem(GOALS_KEY, JSON.stringify(next));
            setGoals(next); setEditing(null); setGoalError(null);
        } catch { setGoalError("Не удалось сохранить цель на этом устройстве."); }
    }

    return <section className="space-y-4" aria-label="Недельный обзор">
        <div className="flex flex-wrap items-end justify-between gap-3">
            <div><h2 className="text-xl font-semibold">Недельный обзор</h2><p className="text-sm text-muted-foreground">Посмотрите динамику и задайте ориентиры для групп.</p></div>
            <div className="flex items-center gap-2">
                <Button variant="outline" size="sm" onClick={() => { setLoading(true); setOffset((n) => n - 1); }}>← Ранее</Button>
                <span className="text-sm">{offset === 0 ? "Эта неделя" : `${weekDays(offset)[0].key} — ${weekDays(offset)[6].key}`}</span>
                <Button variant="outline" size="sm" disabled={offset >= 0} onClick={() => { setLoading(true); setOffset((n) => n + 1); }}>Позже →</Button>
            </div>
        </div>
        {loading && <p className="text-sm text-muted-foreground">Загрузка недельного обзора…</p>}
        {error && <p role="alert" className="text-sm text-destructive">Не удалось загрузить обзор: {error}</p>}
        {!loading && data && previous && <>
            <div className="grid gap-4 md:grid-cols-3">
                <Card><CardHeader><CardTitle className="text-sm">Учтено за неделю</CardTitle></CardHeader><CardContent><p className="text-2xl font-semibold">{duration(groups.reduce((sum, group) => sum + group.totalSeconds, 0))}</p><p className="mt-1 text-xs text-muted-foreground">Сумма времени групп, не обязательно время за компьютером.</p></CardContent></Card>
                <Card><CardHeader><CardTitle className="text-sm">Предыдущая неделя целиком</CardTitle></CardHeader><CardContent><p className="text-2xl font-semibold">{duration(previous.groups.reduce((sum, group) => sum + group.totalSeconds, 0))}</p><p className="mt-1 text-xs text-muted-foreground">{offset === 0 ? "Текущая неделя ещё не завершена." : "Предыдущий календарный период."}</p></CardContent></Card>
                <Card><CardHeader><CardTitle className="text-sm">Больше всего времени</CardTitle></CardHeader><CardContent><p className="text-lg font-semibold break-words">{groups[0]?.name ?? "Пока нет данных"}</p><p className="mt-1 text-xs text-muted-foreground">{groups[0] ? duration(groups[0].totalSeconds) : "Добавьте приложения в группы."}</p></CardContent></Card>
            </div>
            <div className="grid gap-4 lg:grid-cols-2">
                <Card><CardHeader><CardTitle className="text-base">Динамика по дням</CardTitle>{groups.length === 0 && <p className="text-sm text-muted-foreground">За эту неделю записей нет.</p>}<label className="text-sm text-muted-foreground">Группа <select aria-label="Группа для динамики" value={selectedGroup?.groupId ?? ""} onChange={(e) => setSelected(e.target.value)} className="ml-2 max-w-full rounded border border-border bg-background px-2 py-1 text-foreground">{groups.map((g) => <option key={g.groupId} value={g.groupId}>{g.name}</option>)}</select></label></CardHeader><CardContent><ResponsiveContainer width="100%" height={230}><LineChart data={chart} margin={{ top: 12, right: 12, bottom: 4, left: 0 }}><CartesianGrid strokeDasharray="3 3"/><XAxis dataKey="label" fontSize={12} stroke="var(--muted-foreground)"/><YAxis fontSize={12} stroke="var(--muted-foreground)" tickFormatter={(value: number) => `${Number((value / 3600).toFixed(1))} ч`} width={48}/><Tooltip formatter={(value) => typeof value === "number" ? duration(value) : "Нет данных"}/><Line name="Учтено" type="monotone" dataKey="seconds" stroke={selectedGroup?.color ?? "#64748b"} strokeWidth={3} connectNulls={false}/></LineChart></ResponsiveContainer><p className="text-xs text-muted-foreground">Дни без записей показаны нулём; будущие дни не показаны.</p></CardContent></Card>
                <Card><CardHeader><CardTitle className="text-base">Ориентиры на неделю</CardTitle><p className="text-sm text-muted-foreground">Цели хранятся на этом устройстве и не меняют записанные сессии. Для прошлых недель показаны текущие цели.</p></CardHeader><CardContent className="space-y-4">{goalGroups.length === 0 && <p className="text-sm text-muted-foreground">Создайте группу, чтобы задать цель.</p>}{goalGroups.map((group) => {
                    const goal = goals[group.groupId];
                    const target = goal ? goal.minutes * 60 : 0;
                    const delta = Math.abs(group.totalSeconds - target);
                    return <div key={group.groupId} className="border-b border-border pb-4 last:border-0 last:pb-0">
                        <div className="flex flex-wrap items-center justify-between gap-2"><div className="min-w-0"><span className="inline-block h-3 w-3 rounded-full mr-2" style={{ backgroundColor: group.color }}/><strong className="break-words">{group.name}</strong><span className="ml-2 text-sm text-muted-foreground">{duration(group.totalSeconds)}</span></div><Button size="sm" variant="outline" onClick={() => { setEditing(group.groupId); setMode(goal?.mode ?? "minimum"); setHours(goal ? String(goal.minutes / 60) : ""); setGoalError(null); }}>{goal ? "Изменить" : "Задать цель"}</Button></div>
                        {goal && <><div className="mt-2 h-2 rounded-full bg-muted" aria-hidden="true"><div className="h-2 rounded-full bg-primary" style={{ width: `${Math.min(100, group.totalSeconds / target * 100)}%` }}/></div><p className="mt-1 text-xs text-muted-foreground">{goal.mode === "minimum" ? "Минимум" : "Предел"}: {duration(target)} · {goal.mode === "minimum" ? (group.totalSeconds >= target ? `Достигнут, сверх цели ${duration(delta)}` : `Осталось ${duration(delta)}`) : (group.totalSeconds > target ? `Превышен на ${duration(delta)}` : `До предела ${duration(delta)}`)}</p></>}
                        {editing === group.groupId && <form className="mt-3 flex flex-wrap items-end gap-2" onSubmit={(e) => { e.preventDefault(); const value = Number(hours.replace(",", ".")); if (!Number.isFinite(value) || value < 1 / 60 || value > 168) { setGoalError("Укажите от одной минуты до 168 часов."); return; } saveGoal(group.groupId, { mode, minutes: Math.round(value * 60) }); }}><label className="text-xs">Тип<select value={mode} onChange={(e) => setMode(e.target.value as Goal["mode"])} className="mt-1 block rounded border border-border bg-background p-2 text-sm"><option value="minimum">Минимум</option><option value="maximum">Предел</option></select></label><label className="text-xs">Часов в неделю<input aria-label="Часов в неделю" value={hours} onChange={(e) => setHours(e.target.value)} inputMode="decimal" className="mt-1 block w-28 rounded border border-border bg-background p-2 text-sm"/></label><Button size="sm" type="submit">Сохранить</Button>{goal && <Button size="sm" type="button" variant="ghost" onClick={() => saveGoal(group.groupId, null)}>Удалить цель</Button>}<Button size="sm" type="button" variant="ghost" onClick={() => setEditing(null)}>Отмена</Button>{goalError && <p role="alert" className="w-full text-xs text-destructive">{goalError}</p>}</form>}
                    </div>;
                })}</CardContent></Card>
            </div>
        </>}
    </section>;
}
