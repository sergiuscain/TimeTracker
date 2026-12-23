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
import { ChevronLeft, ChevronRight } from "lucide-react";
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
        <div className="p-6 max-w-6xl mx-auto space-y-4">

            <div className="flex items-center justify-between flex-wrap gap-3">
                <h1 className="text-2xl font-semibold">Статистика</h1>
                <div className="flex items-center gap-1">
                    {PERIODS.map((p) => (
                        <Button
                            key={p.id}
                            variant={period === p.id ? "default" : "outline"}
                            size="sm"
                            onClick={() => handlePeriodChange(p.id)}
                        >
                            {p.label}
                        </Button>
                    ))}
                </div>
            </div>

            <div className="flex items-center justify-center gap-3">
                <Button
                    variant="outline"
                    size="icon"
                    onClick={() => { setLoading(true); setOffset((o) => o - 1); }}
                    disabled={isAll}
                    title="Предыдущий период"
                >
                    <ChevronLeft className="h-4 w-4" />
                </Button>
                <span className="text-sm font-medium min-w-[160px] text-center select-none">
                    {stats && !loading ? formatPeriodLabel(period, new Date(stats.from + "T00:00:00")) : "…"}
                </span>
                <Button
                    variant="outline"
                    size="icon"
                    onClick={() => { setLoading(true); setOffset((o) => o + 1); }}
                    disabled={!canGoForward}
                    title="Следующий период"
                >
                    <ChevronRight className="h-4 w-4" />
                </Button>
            </div>

            {error && (
                <div className="p-3 rounded-md bg-destructive/10 text-destructive text-sm">{error}</div>
            )}

            {loading && <div className="text-muted-foreground">Загрузка...</div>}

            {!loading && stats && (
                <>
                    <div className="flex flex-wrap items-center gap-3">
                        <button className="text-xl font-semibold enabled:cursor-pointer enabled:hover:underline" disabled={period !== "Day" || !visibleGroups.length}
                            onClick={() => open({ day: stats.from, groups: visibleGroups.map(g => g.groupId) })}>{formatDuration(totalSeconds)} {period === "Day" && "↗"}</button>
                        {stats.groups.map(g => <label key={g.groupId} className="flex min-w-0 items-center gap-2 text-sm cursor-pointer">
                            <input type="checkbox" checked={!hiddenGroups.has(g.groupId)} className="size-4 accent-primary" onChange={() => setHiddenGroups(old => {
                                const next = new Set(old); if (next.has(g.groupId)) next.delete(g.groupId); else next.add(g.groupId); return next;
                            })}/><span className="break-all">{g.name}</span></label>)}
                        {!!hiddenGroups.size && <Button variant="ghost" size="sm" onClick={() => setHiddenGroups(new Set())}>Показать все группы</Button>}
                    </div>
                    <div className="grid md:grid-cols-2 gap-6">
                        <Card>
                            <CardHeader>
                                <CardTitle className="text-base">По группам</CardTitle>
                            </CardHeader>
                            <CardContent>
                                {pieData.length === 0 ? (
                                    <p className="text-sm text-muted-foreground">{stats.groups.length ? "Выберите хотя бы одну группу" : "Нет данных за период"}</p>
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
                                                formatter={(v) =>
                                                    typeof v === "number" ? formatDuration(v) : String(v)
                                                }
                                            />

                                        </PieChart>
                                    </ResponsiveContainer>
                                )}
                                {visibleGroups.map(g => <button key={g.groupId} disabled={period !== "Day"} className="flex w-full items-center gap-2 py-1 text-sm enabled:cursor-pointer enabled:hover:underline" onClick={() => open({ day: stats.from, groups: [g.groupId] })}>
                                    <span className="size-3 rounded-full shrink-0" style={{backgroundColor:g.color}}/><span className="break-all">{g.name}</span><span className="ml-auto shrink-0">{formatDuration(g.totalSeconds)}</span></button>)}
                            </CardContent>
                        </Card>

                        {period === "Day" ? <Card className="min-w-0"><CardHeader><CardTitle>Приложения и сайты</CardTitle>
                            <p className="text-xs text-muted-foreground">Выберите строку, чтобы увидеть сессии</p></CardHeader>
                            <CardContent className="max-h-80 overflow-auto">
                                {!visibleGroups.length && <p className="text-sm text-muted-foreground">Нет выбранных записей</p>}
                                {visibleGroups.flatMap(g => Object.entries(g.apps).map(([name, seconds]) => ({ g, name, seconds })))
                                    .sort((a,b) => b.seconds - a.seconds).map(({ g, name, seconds }) => <button key={name}
                                        onClick={() => open({ day: stats.from, groups: [g.groupId], resource: name })}
                                        className="block w-full cursor-pointer rounded-md p-2 text-left hover:bg-accent">
                                        <span className="flex justify-between gap-2 text-sm"><span className="break-all">{name.startsWith("website:") ? name.slice(8) : stats.processDisplayNames[name] || name}</span><span className="shrink-0 tabular-nums">{formatDuration(seconds)} ↗</span></span>
                                        <span className="mt-1 block h-1 rounded-full bg-muted"><span className="block h-full rounded-full" style={{ width: `${100 * seconds / totalSeconds}%`, backgroundColor: g.color }}/></span>
                                    </button>)}
                            </CardContent></Card> : <Card>
                            <CardHeader>
                                <CardTitle className="text-base">По дням</CardTitle>
                            </CardHeader>
                            <CardContent>
                                {barData.length === 0 || visibleGroups.length === 0 ? (
                                    <p className="text-sm text-muted-foreground">{stats.groups.length && visibleGroups.length === 0 ? "Выберите хотя бы одну группу" : "Нет данных за период"}</p>
                                ) : (
                                    <ResponsiveContainer width="100%" height={210}>
                                        <BarChart data={barData}>
                                            <CartesianGrid strokeDasharray="3 3" />
                                            <XAxis dataKey="date" fontSize={12} stroke="var(--muted-foreground)" />
                                            <YAxis
                                                fontSize={12}
                                                stroke="var(--muted-foreground)"
                                                tickFormatter={(v) => formatDuration(v)}
                                            />
                                            <Tooltip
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

                    {period !== "Day" && <Card><CardHeader><CardTitle>Группы и приложения</CardTitle></CardHeader>
                        <CardContent>{visibleGroups.map(g => <details key={g.groupId} className="py-2"><summary className="cursor-pointer">{g.name} · {formatDuration(g.totalSeconds)}</summary>
                            {Object.entries(g.apps).map(([name, time]) => <p className="pl-5 text-sm" key={name}>{stats.processDisplayNames[name] || name} · {formatDuration(time)}</p>)}
                        </details>)}</CardContent></Card>}
                </>
            )}
            <WeeklyReview revision={revision} />
        </div>
    );
}