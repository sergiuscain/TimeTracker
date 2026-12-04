import { useEffect, useState } from "react";
import { groupsApi, processesApi } from "@/api/endpoints";
import type { Group, RunningProcess } from "@/api/types";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Plus, X, RefreshCw, Pencil, Trash2, Check } from "lucide-react";

const PRESET_COLORS = [
    "#3b82f6", "#8b5cf6", "#ec4899", "#ef4444",
    "#f59e0b", "#10b981", "#06b6d4", "#6b7280",
];

export function GroupsPage() {
    const [groups, setGroups] = useState<Group[]>([]);
    const [selectedGroup, setSelectedGroup] = useState<Group | null>(null);
    const [processes, setProcesses] = useState<RunningProcess[]>([]);
    const [loading, setLoading] = useState(true);
    const [refreshing, setRefreshing] = useState(false);
    const [error, setError] = useState<string | null>(null);

    const [creating, setCreating] = useState(false);
    const [newName, setNewName] = useState("");
    const [newColor, setNewColor] = useState(PRESET_COLORS[0]);

    const [editingId, setEditingId] = useState<string | null>(null);
    const [editName, setEditName] = useState("");
    const [editColor, setEditColor] = useState("");

    async function load(isRefresh = false) {
        if (isRefresh) setRefreshing(true);
        else setLoading(true);
        setError(null);
        try {
            const [gs, ps] = await Promise.all([
                groupsApi.getAll(),
                processesApi.getAll(), // <-- ИСПРАВЛЕНО: запрашиваем ВСЕ процессы
            ]);

            // Сортируем процессы по имени для удобства поиска
            const sortedProcesses = [...ps].sort((a, b) =>
                a.displayName.localeCompare(b.displayName)
            );

            setGroups(gs);
            setProcesses(sortedProcesses);
            setSelectedGroup((prev) => {
                const updated = prev ? gs.find((g) => g.id === prev.id) ?? gs[0] : gs[0];
                return updated ?? null;
            });
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка загрузки");
        } finally {
            setLoading(false);
            setRefreshing(false);
        }
    }

    useEffect(() => {
        load();
    }, []);

    async function handleCreate() {
        const name = newName.trim();
        if (!name) return;
        try {
            const group = await groupsApi.create(name, newColor);
            setNewName("");
            setNewColor(PRESET_COLORS[0]);
            setCreating(false);
            await load(true);
            setSelectedGroup(group);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка создания");
        }
    }

    async function handleDelete(group: Group) {
        if (!confirm(`Удалить группу «${group.name}»? Сессии сохранятся.`)) return;
        try {
            await groupsApi.delete(group.id);
            if (selectedGroup?.id === group.id) setSelectedGroup(null);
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
            // Передаем и processName, и displayName для красоты
            await groupsApi.addTask(selectedGroup.id, processName, displayName);
            await load(true);
        } catch (e) {
            setError(e instanceof Error ? e.message : "Ошибка добавления");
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

    const available = processes.filter(
        (p) => !selectedGroup?.tasks.some((t) => t.processName === p.processName)
    );

    if (loading) {
        return <div className="p-8 text-gray-500">Загрузка...</div>;
    }

    return (
        <div className="p-8 max-w-6xl mx-auto space-y-6">
            <div className="flex items-center justify-between">
                <h1 className="text-2xl font-semibold">Группы и задачи</h1>
                <div className="flex gap-2">
                    <Button variant="outline" size="sm" onClick={() => load(true)} disabled={refreshing}>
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
                <div className="p-3 rounded-md bg-red-50 text-red-700 text-sm">{error}</div>
            )}

            {creating && (
                <Card>
                    <CardHeader>
                        <CardTitle className="text-base">Новая группа</CardTitle>
                    </CardHeader>
                    <CardContent className="space-y-3">
                        <Input
                            placeholder="Название группы"
                            value={newName}
                            onChange={(e) => setNewName(e.target.value)}
                            onKeyDown={(e) => e.key === "Enter" && handleCreate()}
                            autoFocus
                        />
                        <div className="flex items-center gap-2">
                            <span className="text-sm text-gray-600">Цвет:</span>
                            {PRESET_COLORS.map((c) => (
                                <button
                                    key={c}
                                    type="button"
                                    onClick={() => setNewColor(c)}
                                    className={`w-7 h-7 rounded-full border-2 transition-transform ${newColor === c ? "border-gray-900 scale-110" : "border-transparent"
                                        }`}
                                    style={{ backgroundColor: c }}
                                />
                            ))}
                        </div>
                        <div className="flex gap-2">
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
                    <div key={g.id} className="flex items-center">
                        {editingId === g.id ? (
                            <div className="flex items-center gap-2 p-2 border rounded-md bg-white">
                                <Input
                                    value={editName}
                                    onChange={(e) => setEditName(e.target.value)}
                                    className="h-8 w-40"
                                    autoFocus
                                />
                                <div className="flex gap-1">
                                    {PRESET_COLORS.map((c) => (
                                        <button
                                            key={c}
                                            type="button"
                                            onClick={() => setEditColor(c)}
                                            className={`w-5 h-5 rounded-full border-2 ${editColor === c ? "border-gray-900" : "border-transparent"
                                                }`}
                                            style={{ backgroundColor: c }}
                                        />
                                    ))}
                                </div>
                                <Button size="icon" variant="ghost" onClick={() => saveEdit(g)}>
                                    <Check className="h-4 w-4 text-emerald-600" />
                                </Button>
                                <Button size="icon" variant="ghost" onClick={() => setEditingId(null)}>
                                    <X className="h-4 w-4" />
                                </Button>
                            </div>
                        ) : (
                            <div className="flex items-center gap-1">
                                <Button
                                    variant={selectedGroup?.id === g.id ? "default" : "outline"}
                                    onClick={() => setSelectedGroup(g)}
                                >
                                    <span
                                        className="w-2 h-2 rounded-full mr-2"
                                        style={{ backgroundColor: g.color }}
                                    />
                                    {g.name}
                                </Button>
                                <Button
                                    size="icon"
                                    variant="ghost"
                                    onClick={() => startEdit(g)}
                                    title="Редактировать"
                                >
                                    <Pencil className="h-3.5 w-3.5" />
                                </Button>
                                <Button
                                    size="icon"
                                    variant="ghost"
                                    onClick={() => handleDelete(g)}
                                    title="Удалить"
                                >
                                    <Trash2 className="h-3.5 w-3.5 text-red-500" />
                                </Button>
                            </div>
                        )}
                    </div>
                ))}
                {groups.length === 0 && !creating && (
                    <p className="text-sm text-gray-500">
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
                                    className="flex items-center justify-between px-2 py-1.5 rounded hover:bg-gray-50"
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
                                <p className="text-sm text-gray-500 py-2">
                                    Все процессы уже добавлены в эту группу.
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
                            {selectedGroup.tasks.map((t) => (
                                <div
                                    key={t.id}
                                    className="flex items-center justify-between px-2 py-1.5 rounded bg-accent text-accent-foreground"
                                >
                                    <span className="font-mono text-sm truncate" title={t.displayName || t.processName}>
                                        {t.displayName || t.processName}
                                    </span>
                                    <Button size="icon" variant="ghost" onClick={() => handleRemove(t.id)}>
                                        <X className="h-4 w-4 text-red-500" />
                                    </Button>
                                </div>
                            ))}
                            {selectedGroup.tasks.length === 0 && (
                                <p className="text-sm text-gray-500 py-2">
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