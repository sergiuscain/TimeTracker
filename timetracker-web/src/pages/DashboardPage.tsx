import { useEffect, useState } from "react";
import {
  PieChart, Pie, Cell, ResponsiveContainer, Tooltip, Legend,
  BarChart, Bar, XAxis, YAxis, CartesianGrid,
} from "recharts";
import { statsApi } from "@/api/endpoints";
import type { StatsResult } from "@/api/types";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";

type Period = "Day" | "Week" | "Month" | "Year" | "All";

const PERIODS: { id: Period; label: string }[] = [
  { id: "Day", label: "День" },
  { id: "Week", label: "Неделя" },
  { id: "Month", label: "Месяц" },
  { id: "Year", label: "Год" },
  { id: "All", label: "Всё время" },
];

function formatDuration(seconds: number): string {
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  if (h > 0) return `${h}ч ${m}м`;
  return `${m}м`;
}

export function DashboardPage() {
  const [period, setPeriod] = useState<Period>("Day");
  const [stats, setStats] = useState<StatsResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    setLoading(true);
    setError(null);
    statsApi
      .get(period)
      .then(setStats)
      .catch((e) => setError(e instanceof Error ? e.message : "Ошибка"))
      .finally(() => setLoading(false));
  }, [period]);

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

  return (
    <div className="p-8 max-w-6xl mx-auto space-y-6">
      <div className="flex items-center justify-between flex-wrap gap-3">
        <h1 className="text-2xl font-semibold">Статистика</h1>
        <div className="flex gap-1">
          {PERIODS.map((p) => (
            <Button
              key={p.id}
              variant={period === p.id ? "default" : "outline"}
              size="sm"
              onClick={() => setPeriod(p.id)}
            >
              {p.label}
            </Button>
          ))}
        </div>
      </div>

      {error && (
        <div className="p-3 rounded-md bg-red-50 text-red-700 text-sm">{error}</div>
      )}

      {loading && <div className="text-gray-500">Загрузка...</div>}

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
                  <p className="text-sm text-gray-500">Нет данных</p>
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
                        formatter={(v) => typeof v === "number" ? formatDuration(v) : String(v)}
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
                  <p className="text-sm text-gray-500">Нет данных</p>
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
                        formatter={(v) => typeof v === "number" ? formatDuration(v) : String(v)}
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
                <p className="text-sm text-gray-500">Нет данных за период</p>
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