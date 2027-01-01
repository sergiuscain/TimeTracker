import type { Selection } from "@/components/Focus";
import { useEffect, useState } from "react";
import {
    PieChart, Pie, Cell, ResponsiveContainer, Tooltip,
    BarChart, Bar, XAxis, YAxis, CartesianGrid,
} from "recharts";
import { statsApi } from "@/api/endpoints";
import type { StatsResult } from "@/api/types";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Activity, ArrowUpRight, BarChart3, CalendarDays, ChevronLeft, ChevronRight, Clock3, Layers3 } from "lucide-react";
import { WeeklyReview } from "@/components/WeeklyReview";

type Period = "Day" | "Week" | "Month" | "Year" | "All";

const PERIODS: { id: Period; label: string }[] = [
    { id: "Day", label: "День" },
    { id: "Week", label: "Неделя" },
    { id: "Month", label: "Месяц" },
    { id: "Year", label: "Год" },
    { id: "All", label: "Всё время" },
];

const MONTH_NAMES_FULL = [
    "января", "февраля", "марта", "апреля", "мая", "июня",
    "июля", "августа", "сентября", "октября", "ноября", "декабря",
];
const MONTH_NAMES_SHORT = [
    "янв", "фев", "мар", "апр", "май", "июн",
    "июл", "авг", "сен", "окт", "ноя", "дек",
];

function formatDuration(seconds: number): string {
    const h = Math.floor(seconds / 3600);
    const m = Math.floor((seconds % 3600) / 60);
    const s = Math.floor(seconds % 60);

    if (h > 0) return `${h}ч ${m}м`;
    if (m > 0) return `${m}м ${s}с`;
    return `${s}с`;
}

function formatPeriodLabel(period: Period, now: Date): string {

    const year = now.getFullYear();
    const month = now.getMonth();
    const day = now.getDate();

    switch (period) {
        case "Day": {
            const d = new Date(year, month, day);
            return `${d.getDate()} ${MONTH_NAMES_FULL[d.getMonth()]} ${d.getFullYear()}`;
        }
        case "Week": {
            const dayOfWeek = now.getDay();
            const daysToMonday = dayOfWeek === 0 ? -6 : 1 - dayOfWeek;
            const monday = new Date(year, month, day + daysToMonday * 7);
            const sunday = new Date(year, month, day + daysToMonday + 6);
            if (monday.getMonth() === sunday.getMonth()) {
                return `${monday.getDate()}–${sunday.getDate()} ${MONTH_NAMES_FULL[monday.getMonth()]} ${monday.getFullYear()}`;
            }
            return `${monday.getDate()} ${MONTH_NAMES_SHORT[monday.getMonth()]} – ${sunday.getDate()} ${MONTH_NAMES_SHORT[sunday.getMonth()]} ${sunday.getFullYear()}`;
        }
        case "Month": {
            const d = new Date(year, month, 1);
            return `${MONTH_NAMES_FULL[d.getMonth()]} ${d.getFullYear()}`;
        }
        case "Year": {
            return `${year} год`;
        }
        case "All": {
            return "Всё время";
        }
    }
}

export function DashboardPage({ open, applicationsRevision }: { open: (selection: Selection) => void; applicationsRevision: number }) {
    const [revision, refresh] = useState(0);
    useEffect(() => {
        let day = new Date().toDateString();
        const reload = () => { day = new Date().toDateString(); refresh(n => n + 1); };
        const timer = setInterval(() => { if (new Date().toDateString() !== day) reload(); }, 1000);
        window.addEventListener("focus", reload);
        document.addEventListener("visibilitychange", reload);
        return () => { clearInterval(timer); window.removeEventListener("focus", reload); document.removeEventListener("visibilitychange", reload); };
    }, []);
    const [period, setPeriod] = useState<Period>("Day");
    const [offset, setOffset] = useState(0);
    const [stats, setStats] = useState<StatsResult | null>(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [hiddenGroups, setHiddenGroups] = useState<Set<string>>(new Set());

    const handlePeriodChange = (p: Period) => {
        if (period !== p || offset !== 0) setLoading(true);
        setPeriod(p);
        setOffset(0);
    };

    useEffect(() => {
        let current = true;
        setLoading(true);
        setError(null);

        statsApi
            .get(period, offset)
            .then((result) => { if (current) setStats(result); })
            .catch((e) => { if (current) { setStats(null); setError(e instanceof Error ? e.message : "Ошибка"); } })
            .finally(() => { if (current) setLoading(false); });
        return () => { current = false; };
    }, [period, offset, revision, applicationsRevision]);

    const visibleGroups = (stats?.groups ?? []).filter((g) => !hiddenGroups.has(g.groupId));
    const totalSeconds = visibleGroups.reduce((s, g) => s + g.totalSeconds, 0);

    const pieData = visibleGroups.map((g) => ({
        id: g.groupId,
        name: g.name,
        value: g.totalSeconds,
        color: g.color,
    }));

    const barData = (stats?.timeline ?? []).map((t) => {
        const date = new Date(t.date);
        const point: Record<string, string | number> = {
            date: date.toLocaleDateString("ru-RU", {
                day: "2-digit",
                month: "2-digit",
            }),
        };
        for (const g of stats?.groups ?? []) {
            point[g.groupId] = t.secondsByGroup[g.groupId] ?? 0;
        }
        return point;
    });

    const isAll = period === "All";
    const isTodayOrFuture = offset >= 0;
    const canGoForward = !isAll && !isTodayOrFuture;

    return (
        <div className="mx-auto max-w-6xl space-y-6 px-4 py-6 sm:px-6 sm:py-8">
            <header className="flex flex-wrap items-end justify-between gap-5">
                <div className="space-y-2">
                    <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-[0.16em] text-muted-foreground">
                        <Activity className="size-4" aria-hidden="true" />
                        Обзор активности
                    </div>
                    <h1 className="text-3xl font-semibold tracking-tight sm:text-4xl">Статистика</h1>
                </div>
            </header>

            <div className="flex flex-wrap items-center justify-between gap-4 rounded-2xl border border-border bg-card p-3 sm:p-4">
                <div className="flex flex-wrap gap-1 rounded-xl bg-muted/60 p-1" role="group" aria-label="Период статистики">
                    {PERIODS.map((p) => (
                        <Button
                            key={p.id}
                            variant="ghost"
                            size="sm"
                            aria-pressed={period === p.id}
                            className={period === p.id
                                ? "h-9 rounded-lg bg-foreground px-3 text-background hover:bg-foreground/90 hover:text-background"
                                : "h-9 rounded-lg px-3 text-muted-foreground hover:bg-card hover:text-foreground"}
                            onClick={() => handlePeriodChange(p.id)}
                        >
                            {p.label}
                        </Button>
                    ))}
                </div>
                <div className="flex items-center gap-2" aria-label="Навигация по периодам">
                    <Button
                        variant="ghost"
                        size="icon"
                        className="size-9 rounded-lg border border-border"
                        onClick={() => { setLoading(true); setOffset((o) => o - 1); }}
                        disabled={isAll}
                        title="Предыдущий период"
                        aria-label="Предыдущий период"
                    >
                        <ChevronLeft className="h-4 w-4" />
                    </Button>
                    <span className="min-w-[150px] select-none text-center text-sm font-medium sm:min-w-[180px]">
                        {stats && !loading ? formatPeriodLabel(period, new Date(stats.from + "T00:00:00")) : "…"}
                    </span>
                    <Button
                        variant="ghost"
                        size="icon"
                        className="size-9 rounded-lg border border-border"
                        onClick={() => { setLoading(true); setOffset((o) => o + 1); }}
                        disabled={!canGoForward}
                        title="Следующий период"
                        aria-label="Следующий период"
                    >
                        <ChevronRight className="h-4 w-4" />
                    </Button>
                </div>
            </div>

            {error && (
                <div role="alert" className="rounded-xl border border-destructive/20 bg-destructive/10 p-4 text-sm text-destructive">{error}</div>
            )}

            {loading && <div role="status" className="rounded-2xl border border-border bg-card p-6 text-sm text-muted-foreground">Загрузка...</div>}

            {!loading && stats && (
                <>
                    <section aria-label="Общая сводка" className="overflow-hidden rounded-2xl border border-border bg-card">
                        <div className="grid gap-6 p-5 sm:p-6 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)] lg:gap-10">
                            <div className="min-w-0 space-y-3">
                                <div className="flex items-center gap-2 text-sm text-muted-foreground">
                                    <Clock3 className="size-4" aria-hidden="true" />
                                    Учтено за период
                                </div>
                                <button
                                    className="inline-flex max-w-full items-center gap-2 rounded-lg text-left text-3xl font-semibold tracking-tight tabular-nums focus-visible:outline-2 focus-visible:outline-offset-4 focus-visible:outline-ring enabled:cursor-pointer enabled:hover:opacity-75 sm:text-4xl"
                                    disabled={period !== "Day" || !visibleGroups.length}
                                    onClick={() => open({ day: stats.from, groups: visibleGroups.map(g => g.groupId) })}
                                >
                                    {formatDuration(totalSeconds)}
                                    {period === "Day" && <ArrowUpRight className="size-5 shrink-0 text-muted-foreground" aria-hidden="true" />}
                                </button>
                                <p className="text-xs leading-relaxed text-muted-foreground">Сумма времени выбранных групп.</p>
                            </div>
                            <div className="min-w-0 border-t border-border pt-5 lg:border-t-0 lg:border-l lg:pt-0 lg:pl-8">
                                <div className="mb-3 flex items-center gap-2 text-sm font-medium">
                                    <Layers3 className="size-4 text-muted-foreground" aria-hidden="true" />
                                    Группы в сводке
                                </div>
                                <div className="flex flex-wrap items-center gap-2">
                                    {stats.groups.map(g => <label key={g.groupId} className="flex min-w-0 max-w-full cursor-pointer items-center gap-2 rounded-lg border border-border bg-background px-3 py-2 text-sm transition-colors hover:bg-muted">
                                        <input type="checkbox" checked={!hiddenGroups.has(g.groupId)} className="size-4 shrink-0 accent-[var(--foreground)]" onChange={() => setHiddenGroups(old => {
                                            const next = new Set(old); if (next.has(g.groupId)) next.delete(g.groupId); else next.add(g.groupId); return next;
                                        })}/><span className="break-all">{g.name}</span></label>)}
                                    {!!hiddenGroups.size && <Button variant="ghost" size="sm" onClick={() => setHiddenGroups(new Set())}>Показать все группы</Button>}
                                </div>
                            </div>
                        </div>
                    </section>
                    <div className="grid gap-4 md:grid-cols-2">
                        <Card className="min-w-0 rounded-2xl py-6 [--card-spacing:--spacing(5)] sm:[--card-spacing:--spacing(6)]">
                            <CardHeader>
                                <div className="flex items-center gap-3">
                                    <span className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-muted text-muted-foreground"><BarChart3 className="size-5" aria-hidden="true" /></span>
                                    <div>
                                        <CardTitle className="font-semibold">По группам</CardTitle>
                                        <p className="mt-1 text-xs text-muted-foreground">Распределение учтённого времени</p>
                                    </div>
                                </div>
                            </CardHeader>
                            <CardContent>
                                {pieData.length === 0 ? (
                                    <p className="rounded-xl bg-muted/40 p-4 text-sm text-muted-foreground">{stats.groups.length ? "Выберите хотя бы одну группу" : "Нет данных за период"}</p>
                                ) : (
                                    <ResponsiveContainer width="100%" height={210}>
                                        <PieChart>
                                            <Pie
                                                data={pieData} isAnimationActive={false}
                                                dataKey="value"
                                                nameKey="name"
                                                cx="50%"
                                                cy="50%"
                                                innerRadius={55} outerRadius={88}
                                                onClick={(_, index) => { if (period === "Day") open({ day: stats.from, groups: [pieData[index].id] }); }}
                                            >
                                                {pieData.map((entry) => (
                                                    <Cell key={entry.id} fill={entry.color} />
                                                ))}
                                            </Pie>
                                            <Tooltip
                                                contentStyle={{ backgroundColor: "var(--card)", borderColor: "var(--border)", borderRadius: 12, color: "var(--card-foreground)" }}
                                                formatter={(v) =>
                                                    typeof v === "number" ? formatDuration(v) : String(v)
                                                }
                                            />
                                        </PieChart>
                                    </ResponsiveContainer>
                                )}
                                <div className="space-y-1">
                                    {visibleGroups.map(g => <button key={g.groupId} disabled={period !== "Day"} className="flex w-full items-center gap-3 rounded-lg px-2 py-2 text-left text-sm focus-visible:outline-2 focus-visible:outline-ring enabled:cursor-pointer enabled:hover:bg-muted/60" onClick={() => open({ day: stats.from, groups: [g.groupId] })}>
                                        <span className="size-2.5 shrink-0 rounded-full" style={{backgroundColor:g.color}}/><span className="min-w-0 break-all">{g.name}</span><span className="ml-auto shrink-0 font-medium tabular-nums">{formatDuration(g.totalSeconds)}</span></button>)}
                                </div>
                            </CardContent>
                        </Card>

                        {period === "Day" ? <Card className="min-w-0 rounded-2xl py-6 [--card-spacing:--spacing(5)] sm:[--card-spacing:--spacing(6)]">
                            <CardHeader>
                                <div className="flex items-center gap-3">
                                    <span className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-muted text-muted-foreground"><Activity className="size-5" aria-hidden="true" /></span>
                                    <div>
                                        <CardTitle className="font-semibold">Приложения и сайты</CardTitle>
                                        <p className="mt-1 text-xs text-muted-foreground">Выберите строку, чтобы увидеть сессии</p>
                                    </div>
                                </div>
                            </CardHeader>
                            <CardContent className="max-h-80 space-y-1 overflow-auto">
                                {!visibleGroups.length && <p className="rounded-xl bg-muted/40 p-4 text-sm text-muted-foreground">Нет выбранных записей</p>}
                                {visibleGroups.flatMap(g => Object.entries(g.apps).map(([name, seconds]) => ({ g, name, seconds })))
                                    .sort((a,b) => b.seconds - a.seconds).map(({ g, name, seconds }) => <button key={`${g.groupId}/${name}`}
                                        onClick={() => open({ day: stats.from, groups: [g.groupId], resource: name })}
                                        className="block w-full cursor-pointer rounded-xl p-3 text-left transition-colors hover:bg-muted/60 focus-visible:outline-2 focus-visible:outline-ring">
                                        <span className="flex justify-between gap-3 text-sm"><span className="min-w-0 break-all font-medium">{name.startsWith("website:") ? name.slice(8) : stats.processDisplayNames[name] || name}</span><span className="shrink-0 text-muted-foreground tabular-nums">{formatDuration(seconds)} ↗</span></span>
                                        <span className="mt-3 block h-1.5 rounded-full bg-muted"><span className="block h-full rounded-full" style={{ width: `${100 * seconds / totalSeconds}%`, backgroundColor: g.color }}/></span>
                                    </button>)}
                            </CardContent></Card> : <Card className="min-w-0 rounded-2xl py-6 [--card-spacing:--spacing(5)] sm:[--card-spacing:--spacing(6)]">
                            <CardHeader>
                                <div className="flex items-center gap-3">
                                    <span className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-muted text-muted-foreground"><CalendarDays className="size-5" aria-hidden="true" /></span>
                                    <div>
                                        <CardTitle className="font-semibold">По дням</CardTitle>
                                        <p className="mt-1 text-xs text-muted-foreground">Динамика за выбранный период</p>
                                    </div>
                                </div>
                            </CardHeader>
                            <CardContent>
                                {barData.length === 0 || visibleGroups.length === 0 ? (
                                    <p className="rounded-xl bg-muted/40 p-4 text-sm text-muted-foreground">{stats.groups.length && visibleGroups.length === 0 ? "Выберите хотя бы одну группу" : "Нет данных за период"}</p>
                                ) : (
                                    <ResponsiveContainer width="100%" height={210}>
                                        <BarChart data={barData}>
                                            <CartesianGrid stroke="var(--border)" strokeDasharray="3 3" vertical={false} />
                                            <XAxis dataKey="date" fontSize={12} stroke="var(--muted-foreground)" />
                                            <YAxis
                                                fontSize={12}
                                                stroke="var(--muted-foreground)"
                                                tickFormatter={(v) => formatDuration(v)}
                                            />
                                            <Tooltip
                                                contentStyle={{ backgroundColor: "var(--card)", borderColor: "var(--border)", borderRadius: 12, color: "var(--card-foreground)" }}
                                                formatter={(v) =>
                                                    typeof v === "number" ? formatDuration(v) : String(v)
                                                }
                                            />
                                            {visibleGroups.map((g) => (
                                                <Bar
                                                    key={g.groupId}
                                                    dataKey={g.groupId}
                                                    name={g.name}
                                                    stackId="a"
                                                    fill={g.color}
                                                />
                                            ))}
                                        </BarChart>
                                    </ResponsiveContainer>
                                )}
                            </CardContent>
                        </Card>}
                    </div>

                    {period !== "Day" && <Card className="rounded-2xl py-6 [--card-spacing:--spacing(5)] sm:[--card-spacing:--spacing(6)]">
                        <CardHeader>
                            <CardTitle className="font-semibold">Группы и приложения</CardTitle>
                            <p className="text-xs text-muted-foreground">Раскройте группу, чтобы посмотреть приложения.</p>
                        </CardHeader>
                        <CardContent className="space-y-2">{visibleGroups.map(g => <details key={g.groupId} className="rounded-xl border border-border bg-background px-4 py-3">
                            <summary className="cursor-pointer break-words text-sm font-medium">{g.name} · {formatDuration(g.totalSeconds)}</summary>
                            {Object.entries(g.apps).map(([name, time]) => <p className="mt-2 break-all pl-5 text-sm text-muted-foreground" key={name}>{stats.processDisplayNames[name] || name} · {formatDuration(time)}</p>)}
                        </details>)}</CardContent></Card>}
                </>
            )}
            <div className="border-t border-border pt-6 [&_[data-slot=card]]:rounded-2xl">
                <WeeklyReview revision={revision} />
            </div>
        </div>
    );
}