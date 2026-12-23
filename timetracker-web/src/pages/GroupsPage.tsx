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
            <div className="flex items-center gap-3">
                <span className="text-sm font-medium">Цвет:</span>
                <div
                    className="w-8 h-8 rounded-md border shadow-sm"
                    style={{ backgroundColor: HEX_RE.test(draft) ? draft : value }}
                />
                <Input
                    value={draft}
                    onChange={(e) => handleText(e.target.value)}
                    className="w-28 h-8 font-mono text-sm uppercase"
                    maxLength={7}
                    spellCheck={false}
                />
            </div>

            <div className="grid grid-cols-8 gap-2 p-3 rounded-lg border bg-muted/40 w-fit">
                {COLOR_PALETTE.map((color) => {
                    const selected = value.toLowerCase() === color.toLowerCase();
                    return (
                        <button
                            key={color}
                            type="button"
                            title={color}
                            onClick={() => onChange(color)}
                            className={`w-7 h-7 rounded-full border-2 transition-transform hover:scale-110 ${selected
                                ? "border-foreground scale-110 shadow-md"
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
            const apps = stats.groups.find(g => g.groupId === source.id)?.apps ?? {};
            const seconds = Object.entries(apps).reduce((sum, [name, time]) => match(name)?.task.id === task ? sum + time : sum, 0);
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
        return <div className="p-8 text-muted-foreground">Загрузка...</div>;
    }

    return (
        <div className="p-8 max-w-6xl mx-auto space-y-6">
            <div className="flex items-center justify-between">
                <h1 className="text-2xl font-semibold">Группы и задачи</h1>
                <div className="flex gap-2">
                    <Button
                        variant="outline"
                        size="sm"
                        onClick={() => load(true)}
                        disabled={refreshing}
                    >
                        <RefreshCw className={`h-4 w-4 mr-2 ${refreshing ? "animate-spin" : ""}`} />
                        {refreshing ? "Обновление..." : "Обновить"}
                    </Button>
                    <Button size="sm" onClick={() => setCreating((v) => !v)}>
                        <Plus className="h-4 w-4 mr-2" />
                        Новая группа
                    </Button>
                </div>
            </div>

            {error && (
                <div className="p-3 rounded-md bg-destructive/10 text-destructive text-sm">
                    {error}
                </div>
            )}

            {creating && (
                <Card>
                    <CardHeader>
                        <CardTitle className="text-base">Новая группа</CardTitle>
                    </CardHeader>
                    <CardContent className="space-y-4">
                        <Input
                            placeholder="Название группы"
                            value={newName}
                            onChange={(e) => setNewName(e.target.value)}
                            onKeyDown={(e) => e.key === "Enter" && handleCreate()}
                            autoFocus
                        />
                        <ColorPalettePicker value={newColor} onChange={setNewColor} />
                        <div className="flex gap-2 pt-2">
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

            <div className="flex flex-wrap gap-2">
                {groups.map((g) => (
                    <div key={g.id} className={editingId === g.id ? "w-full" : ""}>
                        {editingId === g.id ? (
                            <div className="w-full flex flex-col gap-3 p-3 border rounded-md bg-card text-card-foreground shadow-sm">
                                <div className="flex items-center gap-2">
                                    <Input
                                        value={editName}
                                        onChange={(e) => setEditName(e.target.value)}
                                        onKeyDown={(e) => e.key === "Enter" && saveEdit(g)}
                                        className="h-8 w-60"
                                        autoFocus
                                    />
                                    <Button size="icon" variant="ghost" onClick={() => saveEdit(g)}>
                                        <Check className="h-4 w-4 text-emerald-600" />
                                    </Button>
                                    <Button size="icon" variant="ghost" onClick={() => setEditingId(null)}>
                                        <X className="h-4 w-4" />
                                    </Button>
                                </div>
                                <ColorPalettePicker value={editColor} onChange={setEditColor} />
                            </div>
                        ) : (
                            <div className="flex items-center gap-1">
                                <Button
                                    variant={selectedGroup?.id === g.id ? "default" : "outline"}
                                    onClick={() => setSelectedGroupId(g.id)}
                                >
                                    <span
                                        className="w-2.5 h-2.5 rounded-full mr-2 shadow-sm"
                                        style={{ backgroundColor: g.color }}
                                    />
                                    {g.name}
                                </Button>
                                <Button size="icon" variant="ghost" onClick={() => startEdit(g)} title="Редактировать">
                                    <Pencil className="h-3.5 w-3.5" />
                                </Button>
                                <Button size="icon" variant="ghost" onClick={() => handleDelete(g)} title="Удалить">
                                    <Trash2 className="h-3.5 w-3.5 text-red-500" />
                                </Button>
                            </div>
                        )}
                    </div>
                ))}
                {groups.length === 0 && !creating && (
                    <p className="text-sm text-muted-foreground">
                        Групп пока нет. Нажми «Новая группа».
                    </p>
                )}
            </div>

            {selectedGroup && (
                <div className="grid md:grid-cols-2 gap-6">
                    <Card>
                        <CardHeader>
                            <CardTitle className="text-base">Запущенные процессы</CardTitle>
                        </CardHeader>
                        <CardContent className="space-y-1 max-h-96 overflow-y-auto">
                            {available.map((p) => (
                                <div
                                    key={p.processName}
                                    className="flex items-center justify-between px-2 py-1.5 rounded hover:bg-accent"
                                >
                                    <span className="text-sm truncate" title={p.displayName}>
                                        {p.displayName}
                                    </span>
                                    <Button
                                        size="icon"
                                        variant="ghost"
                                        onClick={() => handleAdd(p.processName, p.displayName)}
                                    >
                                        <Plus className="h-4 w-4" />
                                    </Button>
                                </div>
                            ))}
                            {available.length === 0 && (
                                <p className="text-sm text-muted-foreground py-2">
                                    Нет процессов, которые ещё можно добавить.
                                </p>
                            )}
                        </CardContent>
                    </Card>

                    <Card>
                        <CardHeader>
                            <CardTitle className="text-base">
                                В группе «{selectedGroup.name}»
                            </CardTitle>
                        </CardHeader>
                        <CardContent className="space-y-1 max-h-96 overflow-y-auto">
                            <form
                                className="flex gap-2 pb-3"
                                onSubmit={(event) => {
                                    event.preventDefault();
                                    void handleAddWebsite();
                                }}
                            >
                                <Input
                                    value={websiteDomain}
                                    onChange={(event) => setWebsiteDomain(event.target.value)}
                                    placeholder="qwen.ai или https://qwen.ai"
                                    aria-label="Домен сайта для группы"
                                />
                                <Button type="submit" size="icon" disabled={!host || existing?.task.processName === `website:${host}`} title="Добавить сайт в группу">
                                    <Plus className="h-4 w-4" />
                                </Button>
                            </form>
                            <p className="text-xs text-muted-foreground pb-2">
                                {!input ? "Домен включает поддомены. Более точное правило важнее. Изменения пересчитают всю историю." : !host ? "Введите корректный домен" :
                                    existing?.task.processName === `website:${host}` ? `${host} уже в группе «${existing.group.name}». Перенос доступен в ней.` :
                                    `${host} и поддомены → «${selectedGroup.name}». ${existing ? `Сейчас: «${existing.group.name}».` : ""} Более точные правила сохранят приоритет. Изменится и прошлая статистика.`}
                            </p>
                            {move && move.source === selectedGroup.id && <div className="space-y-2 py-2 text-sm">
                                <p>{selectedGroup.tasks.find(t => t.id === move.task)?.displayName} · {move.impact}</p>
                                <Button size="sm" onClick={async () => {
                                    try { await api.put(`/groups/${move.source}/tasks/${move.task}/move/${move.destination}`, {}); setMove(undefined); await load(true); }
                                    catch { setError("Не удалось перенести правило. Обновите список."); }
                                }}>Перенести правило</Button><Button variant="ghost" size="sm" onClick={() => setMove(undefined)}>Отмена</Button>
                            </div>}
                            {selectedGroup.tasks.map((t) => (
                                <div
                                    key={t.id}
                                    className="flex items-center justify-between px-2 py-1.5 rounded bg-accent text-accent-foreground"
                                >
                                    <span
                                        className="font-mono text-sm truncate"
                                        title={t.displayName || t.processName}
                                    >
                                        {t.processName.startsWith("website:") ? (
                                            <span className="inline-flex items-center gap-1">
                                                <span className="text-xs text-muted-foreground">Сайт</span>
                                                {t.displayName || t.processName.slice("website:".length)}
                                            </span>
                                        ) : (
                                            t.displayName || t.processName
                                        )}
                                    </span>
                                    {groups.length > 1 && <select className="ml-auto max-w-[42%] rounded bg-background p-1 text-xs text-foreground" aria-label={`Перенести ${t.displayName}`} value="" onChange={event => {
                                        const dest = groups.find(g => g.id === event.target.value);
                                        if (dest) void previewMove(selectedGroup, t.id, dest);
                                    }}><option value="">Перенести…</option>{groups.filter(g => g.id !== selectedGroup.id).map(g => <option key={g.id} value={g.id}>{g.name}</option>)}</select>}
                                    <Button size="icon" variant="ghost" onClick={() => handleRemove(t.id)}>
                                        <X className="h-4 w-4 text-red-500" />
                                    </Button>
                                </div>
                            ))}
                            {selectedGroup.tasks.length === 0 && (
                                <p className="text-sm text-muted-foreground py-2">
                                    Пока пусто. Добавь процессы слева.
                                </p>
                            )}
                        </CardContent>
                    </Card>
                </div>
            )}
        </div>
    );
}
