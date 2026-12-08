import { useEffect, useState } from "react";
import {
    PieChart, Pie, Cell, ResponsiveContainer, Tooltip, Legend,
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

function formatPeriodLabel(period: Period, offset: number): string {
    const now = new Date();
    const year = now.getFullYear();
    const month = now.getMonth();
    const day = now.getDate();

    switch (period) {
        case "Day": {
            const d = new Date(year, month, day + offset);
            return `${d.getDate()} ${MONTH_NAMES_FULL[d.getMonth()]} ${d.getFullYear()}`;
        }
        case "Week": {
            const dayOfWeek = now.getDay();
            const daysToMonday = dayOfWeek === 0 ? -6 : 1 - dayOfWeek;
            const monday = new Date(year, month, day + daysToMonday + offset * 7);
            const sunday = new Date(monday.getTime() + 6 * 24 * 60 * 60 * 1000);
            if (monday.getMonth() === sunday.getMonth()) {
                return `${monday.getDate()}–${sunday.getDate()} ${MONTH_NAMES_FULL[monday.getMonth()]} ${monday.getFullYear()}`;
            }
            return `${monday.getDate()} ${MONTH_NAMES_SHORT[monday.getMonth()]} – ${sunday.getDate()} ${MONTH_NAMES_SHORT[sunday.getMonth()]} ${sunday.getFullYear()}`;
        }
        case "Month": {
            const d = new Date(year, month + offset, 1);
            return `${MONTH_NAMES_FULL[d.getMonth()]} ${d.getFullYear()}`;
        }
        case "Year": {
            return `${year + offset} год`;
        }
        case "All": {
            return "Всё время";
        }
    }
}

export function DashboardPage() {
    const [period, setPeriod] = useState<Period>("Day");
    const [offset, setOffset] = useState(0);
    const [stats, setStats] = useState<StatsResult | null>(null);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState<string | null>(null);
    const [hiddenGroups, setHiddenGroups] = useState<Set<string>>(new Set());

    const handlePeriodChange = (p: Period) => {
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
    }, [period, offset]);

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
        <div className="p-8 max-w-6xl mx-auto space-y-6">
            <h1 className="text-2xl font-semibold">Статистика</h1>
            <div className="flex items-center justify-between flex-wrap gap-3">
                <h2 className="text-xl font-semibold">Статистика за период</h2>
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
                    onClick={() => setOffset((o) => o - 1)}
                    disabled={isAll}
                    title="Предыдущий период"
                >
                    <ChevronLeft className="h-4 w-4" />
                </Button>
                <span className="text-sm font-medium min-w-[160px] text-center select-none">
                    {formatPeriodLabel(period, offset)}
                </span>
                <Button
                    variant="outline"
                    size="icon"
                    onClick={() => setOffset((o) => o + 1)}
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
                    <Card>
                        <CardHeader>
                            <CardTitle className="text-base">
                                Выбранные группы за период: {formatDuration(totalSeconds)}
                            </CardTitle>
                        </CardHeader>
                    </Card>

                    <div className="grid md:grid-cols-2 gap-6">
                        <Card>
                            <CardHeader>
                                <CardTitle className="text-base">По группам</CardTitle>
                            </CardHeader>
                            <CardContent>
                                {pieData.length === 0 ? (
                                    <p className="text-sm text-muted-foreground">{stats.groups.length ? "Выберите хотя бы одну группу ниже" : "Нет данных за период"}</p>
                                ) : (
                                    <ResponsiveContainer width="100%" height={280}>
                                        <PieChart>
                                            <Pie
                                                data={pieData}
                                                dataKey="value"
                                                nameKey="name"
                                                cx="50%"
                                                cy="50%"
                                                outerRadius={90}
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
                                            <Legend verticalAlign="bottom" height={36} />
                                        </PieChart>
                                    </ResponsiveContainer>
                                )}
                            </CardContent>
                        </Card>

                        <Card>
                            <CardHeader>
                                <CardTitle className="text-base">По дням</CardTitle>
                            </CardHeader>
                            <CardContent>
                                {barData.length === 0 || visibleGroups.length === 0 ? (
                                    <p className="text-sm text-muted-foreground">{stats.groups.length && visibleGroups.length === 0 ? "Выберите хотя бы одну группу ниже" : "Нет данных за период"}</p>
                                ) : (
                                    <ResponsiveContainer width="100%" height={280}>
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
                        </Card>
                    </div>

                    <Card>
                        <CardHeader>
                            <CardTitle className="text-base">Группы и приложения</CardTitle>
                            <p className="text-sm text-muted-foreground">Снимите отметку, чтобы скрыть группу из графиков и суммы.</p>
                            {hiddenGroups.size > 0 && (
                                <Button variant="outline" size="sm" className="self-start" onClick={() => setHiddenGroups(new Set())}>
                                    Показать все группы
                                </Button>
                            )}
                        </CardHeader>
                        <CardContent className="space-y-3">
                            {stats.groups.length === 0 && (
                                <p className="text-sm text-muted-foreground">Нет данных за период</p>
                            )}
                            {stats.groups.map((g) => (
                                <div key={g.groupId} className="space-y-1">
                                    <label className="flex cursor-pointer items-center justify-between gap-4 rounded-md px-2 py-2 hover:bg-muted">
                                        <div className="flex min-w-0 items-center gap-3">
                                            <input
                                                type="checkbox"
                                                checked={!hiddenGroups.has(g.groupId)}
                                                onChange={() => setHiddenGroups((previous) => {
                                                    const next = new Set(previous);
                                                    if (next.has(g.groupId)) next.delete(g.groupId);
                                                    else next.add(g.groupId);
                                                    return next;
                                                })}
                                                className="h-4 w-4 accent-primary"
                                            />
                                            <span
                                                className="w-3 h-3 rounded-full"
                                                style={{ backgroundColor: g.color }}
                                            />
                                            <span className="text-sm font-medium break-words">{g.name}</span>
                                        </div>
                                        <span className="text-sm font-medium">
                                            {formatDuration(g.totalSeconds)}
                                        </span>
                                    </label>
                                    {/* Приложения внутри группы */}
                                    {Object.entries(g.apps).length > 0 && (
                                        <div className="ml-8 space-y-1">
                                            {Object.entries(g.apps)
                                                .sort(([, a], [, b]) => b - a)
                                                .map(([processName, seconds]) => (
                                                    <div
                                                        key={processName}
                                                        className="flex items-center justify-between px-2 py-1 rounded hover:bg-muted/50"
                                                    >
                                                        <span className="text-xs text-muted-foreground truncate">
                                                            {stats.processDisplayNames[processName] || processName}
                                                        </span>
                                                        <span className="text-xs font-medium">
                                                            {formatDuration(seconds)}
                                                        </span>
                                                    </div>
                                                ))}
                                        </div>
                                    )}
                                </div>
                            ))}
                        </CardContent>
                    </Card>
                </>
            )}
            <WeeklyReview />
        </div>
    );
}