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
    if (h > 0) return `${h}ч ${m}м`;
    return `${m}м`;
}

// Вычисляет диапазон [from, to) в UTC для заданного периода и смещения
function getPeriodRange(period: Period, offset: number): { from: string; to: string } {
    const now = new Date();
    const year = now.getUTCFullYear();
    const month = now.getUTCMonth();
    const day = now.getUTCDate();

    let from: Date;
    let to: Date;

    switch (period) {
        case "Day": {
            from = new Date(Date.UTC(year, month, day + offset));
            to = new Date(Date.UTC(year, month, day + offset + 1));
            break;
        }
        case "Week": {
            const dayOfWeek = now.getUTCDay(); // 0=Sun, 1=Mon, ..., 6=Sat
            const daysToMonday = dayOfWeek === 0 ? -6 : 1 - dayOfWeek;
            const monday = new Date(Date.UTC(year, month, day + daysToMonday + offset * 7));
            from = monday;
            to = new Date(monday.getTime() + 7 * 24 * 60 * 60 * 1000);
            break;
        }
        case "Month": {
            from = new Date(Date.UTC(year, month + offset, 1));
            to = new Date(Date.UTC(year, month + offset + 1, 1));
            break;
        }
        case "Year": {
            from = new Date(Date.UTC(year + offset, 0, 1));
            to = new Date(Date.UTC(year + offset + 1, 0, 1));
            break;
        }
        case "All": {
            from = new Date(Date.UTC(2000, 0, 1));
            to = now;
            break;
        }
    }

    return { from: from.toISOString(), to: to.toISOString() };
}

// Формирует читаемую подпись периода
function formatPeriodLabel(period: Period, offset: number): string {
    const now = new Date();
    const year = now.getUTCFullYear();
    const month = now.getUTCMonth();
    const day = now.getUTCDate();

    switch (period) {
        case "Day": {
            const d = new Date(Date.UTC(year, month, day + offset));
            return `${d.getUTCDate()} ${MONTH_NAMES_FULL[d.getUTCMonth()]} ${d.getUTCFullYear()}`;
        }
        case "Week": {
            const dayOfWeek = now.getUTCDay();
            const daysToMonday = dayOfWeek === 0 ? -6 : 1 - dayOfWeek;
            const monday = new Date(Date.UTC(year, month, day + daysToMonday + offset * 7));
            const sunday = new Date(monday.getTime() + 6 * 24 * 60 * 60 * 1000);
            if (monday.getUTCMonth() === sunday.getUTCMonth()) {
                return `${monday.getUTCDate()}–${sunday.getUTCDate()} ${MONTH_NAMES_FULL[monday.getUTCMonth()]} ${monday.getUTCFullYear()}`;
            }
            return `${monday.getUTCDate()} ${MONTH_NAMES_SHORT[monday.getUTCMonth()]} – ${sunday.getUTCDate()} ${MONTH_NAMES_SHORT[sunday.getUTCMonth()]} ${sunday.getUTCFullYear()}`;
        }
        case "Month": {
            const d = new Date(Date.UTC(year, month + offset, 1));
            return `${MONTH_NAMES_FULL[d.getUTCMonth()]} ${d.getUTCFullYear()}`;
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

    // При смене периода сбрасываем смещение на 0 (текущий период)
    const handlePeriodChange = (p: Period) => {
        setPeriod(p);
        setOffset(0);
    };

    useEffect(() => {
        setLoading(true);
        setError(null);

        const { from, to } = getPeriodRange(period, offset);

        statsApi
            .get(period, from, to)
            .then(setStats)
            .catch((e) => setError(e instanceof Error ? e.message : "Ошибка"))
            .finally(() => setLoading(false));
    }, [period, offset]);

    const totalSeconds = stats?.groups.reduce((s, g) => s + g.totalSeconds, 0) ?? 0;

    const pieData = (stats?.groups ?? []).map((g) => ({
        name: g.name,
        value: g.totalSeconds,
        color: g.color,
    }));

    const barData = (stats?.timeline ?? []).map((t) => {
        const point: Record<string, string | number> = {
            date: new Date(t.dateUtc).toLocaleDateString("ru-RU", {
                day: "2-digit",
                month: "2-digit",
            }),
        };
        for (const g of stats?.groups ?? []) {
            point[g.name] = t.secondsByGroup[g.groupId] ?? 0;
        }
        return point;
    });

    // Кнопку "вперёд" блокируем для "All" и для "Day" если смотрим сегодня или будущее
    const isAll = period === "All";
    const isTodayOrFuture = period === "Day" && offset >= 0;
    const canGoForward = !isAll && !isTodayOrFuture;

    return (
        <div className="p-8 max-w-6xl mx-auto space-y-6">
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

            {/* Навигация по периодам */}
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
                                Всего за период: {formatDuration(totalSeconds)}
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
                                    <p className="text-sm text-muted-foreground">Нет данных</p>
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
                                                {pieData.map((entry, i) => (
                                                    <Cell key={i} fill={entry.color} />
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
                                {barData.length === 0 ? (
                                    <p className="text-sm text-muted-foreground">Нет данных</p>
                                ) : (
                                    <ResponsiveContainer width="100%" height={280}>
                                        <BarChart data={barData}>
                                            <CartesianGrid strokeDasharray="3 3" />
                                            <XAxis dataKey="date" fontSize={12} />
                                            <YAxis
                                                fontSize={12}
                                                tickFormatter={(v) => formatDuration(v)}
                                            />
                                            <Tooltip
                                                formatter={(v) =>
                                                    typeof v === "number" ? formatDuration(v) : String(v)
                                                }
                                            />
                                            {(stats.groups ?? []).map((g) => (
                                                <Bar
                                                    key={g.groupId}
                                                    dataKey={g.name}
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
                            <CardTitle className="text-base">Детализация по группам</CardTitle>
                        </CardHeader>
                        <CardContent className="space-y-2">
                            {stats.groups.length === 0 && (
                                <p className="text-sm text-muted-foreground">Нет данных за период</p>
                            )}
                            {stats.groups.map((g) => (
                                <div
                                    key={g.groupId}
                                    className="flex items-center justify-between py-1.5"
                                >
                                    <div className="flex items-center gap-2">
                                        <span
                                            className="w-3 h-3 rounded-full"
                                            style={{ backgroundColor: g.color }}
                                        />
                                        <span className="text-sm">{g.name}</span>
                                    </div>
                                    <span className="text-sm font-medium">
                                        {formatDuration(g.totalSeconds)}
                                    </span>
                                </div>
                            ))}
                        </CardContent>
                    </Card>
                </>
            )}
        </div>
    );
}