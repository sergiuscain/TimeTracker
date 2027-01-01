import { api } from "@/api/client";
import { statsApi } from "@/api/endpoints";
import { useCallback, useEffect, useRef, useState } from "react";
import { groupsApi, processesApi } from "@/api/endpoints";
import type { Group, RunningProcess } from "@/api/types";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Plus, X, RefreshCw, Pencil, Trash2, Check } from "lucide-react";

const COLOR_PALETTE = [
    "#ef4444", "#dc2626", "#b91c1c", "#f97316", "#ea580c", "#c2410c",
    "#f59e0b", "#d97706", "#b45309", "#eab308", "#ca8a04", "#a16207",
    "#84cc16", "#65a30d", "#4d7c0f", "#22c55e", "#16a34a", "#15803d",
    "#10b981", "#059669", "#047857", "#14b8a6", "#0d9488", "#0f766e",
    "#06b6d4", "#0891b2", "#0e7490", "#0ea5e9", "#0284c7", "#0369a1",
    "#3b82f6", "#2563eb", "#1d4ed8", "#6366f1", "#4f46e5", "#4338ca",
    "#8b5cf6", "#7c3aed", "#6d28d9", "#a855f7", "#9333ea", "#7e22ce",
    "#d946ef", "#c026d3", "#a21caf", "#ec4899", "#db2777", "#be185d",
    "#f43f5e", "#e11d48", "#be123c", "#fb7185", "#f472b6", "#c084fc",
    "#78716c", "#57534e", "#44403c", "#64748b", "#475569", "#334155",
    "#1e293b", "#0f172a", "#020617", "#e2e8f0", "#cbd5e1",
    "#ffffff", "#000000",
];

const HEX_RE = /^#[0-9a-fA-F]{6}$/;

function ColorPalettePicker({
    value,
    onChange,
}: {
    value: string;
    onChange: (val: string) => void;
}) {
    const [draft, setDraft] = useState(value);

    useEffect(() => {
        setDraft(value);
    }, [value]);

    function handleText(raw: string) {
        const val = raw.startsWith("#") ? raw : `#${raw}`;
        if (!/^#[0-9a-fA-F]{0,6}$/.test(val)) return;
        setDraft(val);
        if (HEX_RE.test(val)) onChange(val.toLowerCase());
    }

    return (
        <div className="space-y-3">
            <div className="flex flex-wrap items-center gap-3">
                <span className="text-sm font-medium">Цвет:</span>
                <div
                    className="size-8 shrink-0 rounded-lg border border-border shadow-sm"
                    style={{ backgroundColor: HEX_RE.test(draft) ? draft : value }}
                />
                <Input
                    value={draft}
                    onChange={(e) => handleText(e.target.value)}
                    className="h-9 w-28 font-mono text-sm uppercase"
                    aria-label="Цвет группы в формате HEX"
                    maxLength={7}
                    spellCheck={false}
                />
            </div>

            <div className="grid w-fit max-w-full grid-cols-8 gap-1.5 rounded-xl border border-border bg-muted/40 p-2 sm:gap-2 sm:p-3">
                {COLOR_PALETTE.map((color) => {
                    const selected = value.toLowerCase() === color.toLowerCase();
                    return (
                        <button
                            key={color}
                            type="button"
                            title={color}
                            aria-label={`Выбрать цвет ${color}`}
                            aria-pressed={selected}
                            onClick={() => onChange(color)}
                            className={`size-6 rounded-full border-2 transition-transform hover:scale-110 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring sm:size-7 ${selected
                                ? "scale-110 border-foreground shadow-md"
                                : "border-transparent"
                                }`}
                            style={{ backgroundColor: color }}
                        />
                    );
                })}
            </div>
        </div>
    );
}

export function GroupsPage({ applicationsRevision }: { applicationsRevision: number }) {
    const [groups, setGroups] = useState<Group[]>([]);
    const [selectedGroupId, setSelectedGroupId] = useState<string | null>(null);
    const selectedGroup = groups.find((group) => group.id === selectedGroupId) ?? groups[0];
    const [processes, setProcesses] = useState<RunningProcess[]>([]);
    const [loading, setLoading] = useState(true);
    const [refreshing, setRefreshing] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const request = useRef<AbortController | null>(null);

    const [creating, setCreating] = useState(false);
    const [newName, setNewName] = useState("");
    const [newColor, setNewColor] = useState("#3b82f6");
    const [websiteDomain, setWebsiteDomain] = useState("");

    const [editingId, setEditingId] = useState<string | null>(null);
    const [editName, setEditName] = useState("");
    const [editColor, setEditColor] = useState("#3b82f6");

    const load = useCallback(async (isRefresh = false) => {
        request.current?.abort();
        const controller = new AbortController();
        request.current = controller;
        const { signal } = controller;
        if (isRefresh) setRefreshing(true);
        else setLoading(true);
        setError(null);
        try {
            const [gs, ps] = await Promise.all([
                groupsApi.getAll(signal),
                processesApi.getAll(signal),
            ]);
            if (signal.aborted) return;

            const sortedProcesses = [...ps].sort((a, b) =>
                a.displayName.localeCompare(b.displayName)
            );

            setGroups(gs);
            setProcesses(sortedProcesses);
            setSelectedGroupId((id) => gs.some((group) => group.id === id) ? id : gs[0]?.id ?? null);
        } catch (e) {
            if (!signal.aborted) setError(e instanceof Error ? e.message : "Ошибка загрузки");
        } finally {
            if (!signal.aborted) {
                setLoading(false);
                setRefreshing(false);
            }
        }
    }, []);

    useEffect(() => {
        void load();
        return () => request.current?.abort();
    }, [applicationsRevision, load]);

    async function handleCreate() {
        const name = newName.trim();
        if (!name) return;
        try {
            const group = await groupsApi.create(name, newColor);
            setNewName("");
            setNewColor("#3b82f6");
            setCreating(false);
            setSelectedGroupId(group.id);
            await load(true);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка создания");
        }
    }

    async function handleDelete(group: Group) {
        if (!confirm(`Удалить группу «${group.name}»? Сессии сохранятся.`)) return;
        try {
            await groupsApi.delete(group.id);
            await load(true);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка удаления");
        }
    }

    function startEdit(group: Group) {
        setEditingId(group.id);
        setEditName(group.name);
        setEditColor(group.color);
    }

    async function saveEdit(group: Group) {
        const name = editName.trim();
        if (!name) return;
        try {
            await groupsApi.update(group.id, name, editColor);
            setEditingId(null);
            await load(true);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка сохранения");
        }
    }

    async function handleAdd(processName: string, displayName: string) {
        if (!selectedGroup) return;
        try {
            await groupsApi.addTask(selectedGroup.id, processName, displayName);
            await load(true);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка добавления");
        }
    }

    const [move, setMove] = useState<{ source: string; task: string; destination: string; impact: string }>();
    const input = websiteDomain.trim();
    function parseHost() {
        try {
            const url = new URL(input.includes("://") ? input : `https://${input}`);
            return ["http:", "https:"].includes(url.protocol) ? url.hostname.replace(/\.$/, "").toLowerCase() : "";
        } catch { return ""; }
    }
    const host = parseHost();
    const rules = groups.flatMap(group => group.tasks.filter(t => t.isEnabled).map(task => ({ group, task })))
        .sort((a,b) => b.task.processName.length - a.task.processName.length);
    function match(resource: string) {
        return rules.find(({task}) => task.processName === resource || (resource.startsWith("website:") &&
            task.processName.startsWith("website:") && resource.endsWith("." + task.processName.slice(8))));
    }
    const existing = match(`website:${host}`);
    async function previewMove(source: Group, task: string, destination: Group) {
        setMove(undefined);
        try {
            const stats = await statsApi.get("All", 0);
            const seconds = stats.secondsByRule[task] ?? 0;
            setMove({ source: source.id, task, destination: destination.id,
                impact: `За всю историю: «${source.name}» → «${destination.name}» · ${Math.floor(seconds / 3600)} ч ${Math.floor(seconds / 60) % 60} мин ${seconds % 60} с. Сами сессии не изменятся.` });
        } catch { setError("Не удалось рассчитать перенос."); }
    }

    async function handleAddWebsite() {
        if (!selectedGroup || !host) return;
        try {
            await groupsApi.addTask(selectedGroup.id, `website:${host}`, host);
            setWebsiteDomain("");
            await load(true);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка добавления сайта");
        }
    }

    async function handleRemove(taskId: string) {
        if (!selectedGroup) return;
        try {
            await groupsApi.removeTask(selectedGroup.id, taskId);
            await load(true);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка удаления");
        }
    }

    const available = processes.filter((process) =>
        !selectedGroup?.tasks.some((task) => task.processName === process.processName) &&
        !groups.some((group) =>
            group.id !== selectedGroup?.id &&
            group.tasks.some((task) => task.isEnabled && task.processName === process.processName)
        )
    );

    if (loading) {
        return <div className="mx-auto max-w-6xl px-4 py-6 text-sm text-muted-foreground sm:px-6 sm:py-8">Загрузка...</div>;
    }

    return (
        <div className="mx-auto max-w-6xl space-y-6 px-4 py-6 sm:px-6 sm:py-8">
            <header className="flex flex-wrap items-end justify-between gap-5">
                <div className="min-w-0 space-y-2">
                    <p className="text-xs font-semibold uppercase tracking-[0.16em] text-muted-foreground">Организация активности</p>
                    <h1 className="text-3xl font-semibold tracking-tight sm:text-4xl">Группы и задачи</h1>
                    <p className="text-sm text-muted-foreground">Объединяйте приложения и сайты в группы.</p>
                </div>
                <div className="flex flex-wrap gap-2">
                    <Button
                        variant="outline"
                        size="sm"
                        className="h-9 rounded-lg px-3"
                        onClick={() => load(true)}
                        disabled={refreshing}
                    >
                        <RefreshCw className={`size-4 ${refreshing ? "animate-spin" : ""}`} />
                        {refreshing ? "Обновление..." : "Обновить"}
                    </Button>
                    <Button size="sm" className="h-9 rounded-lg px-3" onClick={() => setCreating((v) => !v)}>
                        <Plus className="size-4" />
                        Новая группа
                    </Button>
                </div>
            </header>

            {error && (
                <div className="rounded-xl border border-destructive/20 bg-destructive/10 p-4 text-sm text-destructive" role="alert">
                    {error}
                </div>
            )}

            {creating && (
                <Card className="border-border bg-card">
                    <CardHeader>
                        <CardTitle className="text-lg">Новая группа</CardTitle>
                    </CardHeader>
                    <CardContent className="space-y-4">
                        <Input
                            placeholder="Название группы"
                            aria-label="Название новой группы"
                            value={newName}
                            onChange={(e) => setNewName(e.target.value)}
                            onKeyDown={(e) => e.key === "Enter" && handleCreate()}
                            className="h-10 max-w-md"
                            autoFocus
                        />
                        <ColorPalettePicker value={newColor} onChange={setNewColor} />
                        <div className="flex flex-wrap gap-2 pt-2">
                            <Button size="sm" onClick={handleCreate} disabled={!newName.trim()}>
                                Создать
                            </Button>
                            <Button
                                size="sm"
                                variant="outline"
                                onClick={() => {
                                    setCreating(false);
                                    setNewName("");
                                }}
                            >
                                Отмена
                            </Button>
                        </div>
                    </CardContent>
                </Card>
            )}

            <div className="flex flex-wrap items-start gap-2">
                {groups.map((g) => (
                    <div key={g.id} className={editingId === g.id ? "w-full min-w-0" : "max-w-full min-w-0"}>
                        {editingId === g.id ? (
                            <div className="flex w-full flex-col gap-4 rounded-2xl border border-border bg-card p-4 text-card-foreground">
                                <div className="flex min-w-0 items-center gap-2">
                                    <Input
                                        value={editName}
                                        onChange={(e) => setEditName(e.target.value)}
                                        onKeyDown={(e) => e.key === "Enter" && saveEdit(g)}
                                        className="h-9 min-w-0 max-w-60"
                                        aria-label="Название группы"
                                        autoFocus
                                    />
                                    <Button size="icon" variant="ghost" onClick={() => saveEdit(g)} aria-label="Сохранить изменения группы">
                                        <Check className="size-4 text-primary" />
                                    </Button>
                                    <Button size="icon" variant="ghost" onClick={() => setEditingId(null)} aria-label="Отменить редактирование группы">
                                        <X className="size-4" />
                                    </Button>
                                </div>
                                <ColorPalettePicker value={editColor} onChange={setEditColor} />
                            </div>
                        ) : (
                            <div className={`flex max-w-full items-center gap-1 rounded-xl border p-1 ${selectedGroup?.id === g.id ? "border-primary/40 bg-primary/10" : "border-border bg-card"}`}>
                                <Button
                                    variant="ghost"
                                    className="h-9 min-w-0 shrink justify-start px-2 hover:bg-muted"
                                    aria-pressed={selectedGroup?.id === g.id}
                                    title={g.name}
                                    onClick={() => setSelectedGroupId(g.id)}
                                >
                                    <span
                                        className="size-2.5 shrink-0 rounded-full shadow-sm"
                                        style={{ backgroundColor: g.color }}
                                    />
                                    <span className="truncate">{g.name}</span>
                                </Button>
                                <Button size="icon" variant="ghost" className="text-muted-foreground" onClick={() => startEdit(g)} title="Редактировать" aria-label={`Редактировать группу ${g.name}`}>
                                    <Pencil className="size-4" />
                                </Button>
                                <Button size="icon" variant="ghost" className="text-muted-foreground hover:text-destructive" onClick={() => handleDelete(g)} title="Удалить" aria-label={`Удалить группу ${g.name}`}>
                                    <Trash2 className="size-4" />
                                </Button>
                            </div>
                        )}
                    </div>
                ))}
                {groups.length === 0 && !creating && (
                    <p className="w-full rounded-2xl border border-dashed border-border bg-card p-5 text-sm text-muted-foreground">
                        Групп пока нет. Нажми «Новая группа».
                    </p>
                )}
            </div>

            {selectedGroup && (
                <div className="grid min-w-0 gap-6 md:grid-cols-2">
                    <Card className="min-w-0 border-border bg-card">
                        <CardHeader>
                            <CardTitle className="text-lg">Запущенные процессы</CardTitle>
                            <p className="text-sm text-muted-foreground">Добавьте процесс в выбранную группу.</p>
                        </CardHeader>
                        <CardContent className="max-h-96 space-y-1 overflow-y-auto">
                            {available.map((p) => (
                                <div
                                    key={p.processName}
                                    className="flex min-w-0 items-center justify-between gap-3 rounded-xl px-3 py-1.5 transition-colors hover:bg-muted/60"
                                >
                                    <span className="min-w-0 truncate text-sm" title={p.displayName}>
                                        {p.displayName}
                                    </span>
                                    <Button
                                        size="icon"
                                        variant="ghost"
                                        className="text-muted-foreground hover:text-foreground"
                                        aria-label={`Добавить ${p.displayName} в группу`}
                                        onClick={() => handleAdd(p.processName, p.displayName)}
                                    >
                                        <Plus className="size-4" />
                                    </Button>
                                </div>
                            ))}
                            {available.length === 0 && (
                                <p className="rounded-xl bg-muted/40 px-3 py-4 text-sm text-muted-foreground">
                                    Нет процессов, которые ещё можно добавить.
                                </p>
                            )}
                        </CardContent>
                    </Card>

                    <Card className="min-w-0 border-border bg-card">
                        <CardHeader>
                            <CardTitle className="break-words text-lg">
                                В группе «{selectedGroup.name}»
                            </CardTitle>
                            <p className="text-sm text-muted-foreground">Приложения и правила сайтов этой группы.</p>
                        </CardHeader>
                        <CardContent className="max-h-96 space-y-1 overflow-y-auto">
                            <form
                                className="flex min-w-0 gap-2 pb-3"
                                onSubmit={(event) => {
                                    event.preventDefault();
                                    void handleAddWebsite();
                                }}
                            >
                                <Input
                                    value={websiteDomain}
                                    onChange={(event) => setWebsiteDomain(event.target.value)}
                                    className="min-w-0"
                                    placeholder="qwen.ai или https://qwen.ai"
                                    aria-label="Домен сайта для группы"
                                />
                                <Button type="submit" size="icon" disabled={!host || existing?.task.processName === `website:${host}`} title="Добавить сайт в группу" aria-label="Добавить сайт в группу">
                                    <Plus className="size-4" />
                                </Button>
                            </form>
                            <p className="break-words pb-3 text-xs leading-relaxed text-muted-foreground">
                                {!input ? "Домен включает поддомены. Более точное правило важнее. Изменения пересчитают всю историю." : !host ? "Введите корректный домен" :
                                    existing?.task.processName === `website:${host}` ? `${host} уже в группе «${existing.group.name}». Перенос доступен в ней.` :
                                    `${host} и поддомены → «${selectedGroup.name}». ${existing ? `Сейчас: «${existing.group.name}».` : ""} Более точные правила сохранят приоритет. Изменится и прошлая статистика.`}
                            </p>
                            {move && move.source === selectedGroup.id && <div className="my-3 space-y-3 rounded-xl border border-border bg-muted/40 p-3 text-sm">
                                <p className="break-words leading-relaxed">{selectedGroup.tasks.find(t => t.id === move.task)?.displayName} · {move.impact}</p>
                                <div className="flex flex-wrap gap-2">
                                    <Button size="sm" onClick={async () => {
                                        try { await api.put(`/groups/${move.source}/tasks/${move.task}/move/${move.destination}`, {}); setMove(undefined); await load(true); }
                                        catch { setError("Не удалось перенести правило. Обновите список."); }
                                    }}>Перенести правило</Button><Button variant="ghost" size="sm" onClick={() => setMove(undefined)}>Отмена</Button>
                                </div>
                            </div>}
                            {selectedGroup.tasks.map((t) => (
                                <div
                                    key={t.id}
                                    className="flex min-w-0 flex-wrap items-center gap-2 rounded-xl border border-border bg-muted/40 px-3 py-2"
                                >
                                    <span
                                        className="min-w-0 flex-1 truncate text-sm"
                                        title={t.displayName || t.processName}
                                    >
                                        {t.processName.startsWith("website:") ? (
                                            <>
                                                <span className="mr-1.5 text-xs text-muted-foreground">Сайт</span>
                                                {t.displayName || t.processName.slice("website:".length)}
                                            </>
                                        ) : (
                                            t.displayName || t.processName
                                        )}
                                    </span>
                                    {groups.length > 1 && <select className="ml-auto max-w-[42%] rounded-lg border border-border bg-background px-2 py-1.5 text-xs text-foreground outline-none focus-visible:ring-2 focus-visible:ring-ring" aria-label={`Перенести ${t.displayName}`} value="" onChange={event => {
                                        const dest = groups.find(g => g.id === event.target.value);
                                        if (dest) void previewMove(selectedGroup, t.id, dest);
                                    }}><option value="">Перенести…</option>{groups.filter(g => g.id !== selectedGroup.id).map(g => <option key={g.id} value={g.id}>{g.name}</option>)}</select>}
                                    <Button size="icon" variant="ghost" className="text-muted-foreground hover:text-destructive" onClick={() => handleRemove(t.id)} aria-label={`Удалить ${t.displayName || t.processName} из группы`}>
                                        <X className="size-4" />
                                    </Button>
                                </div>
                            ))}
                            {selectedGroup.tasks.length === 0 && (
                                <p className="rounded-xl bg-muted/40 px-3 py-4 text-sm text-muted-foreground">
                                    Пока пусто. Добавь процесс из списка или сайт.
                                </p>
                            )}
                        </CardContent>
                    </Card>
                </div>
            )}
        </div>
    );
}
