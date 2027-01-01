import { useEffect, useState } from 'react';
import { api } from '@/api/client';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';

const key = 'timetracker.weekly-goals.v1';
type Entry = { id: string; date: string };
type Preview = { id: string; digest: string; created: string; first: string | null; last: string | null; count: number; goals: number; groups: number; browserFallback: boolean; journalUntrackedDomains: boolean };
const date = (value: string | null) => value ? new Date(value.endsWith('Z') ? value : value + 'Z').toLocaleString('ru-RU') : '—';

export function Backups() {
    const [files, setFiles] = useState<Entry[]>([]);
    const [preview, setPreview] = useState<Preview>();
    const [message, setMessage] = useState('');
    const [busy, setBusy] = useState(false);
    const list = () => api.get<Entry[]>('/backups').then(setFiles);
    useEffect(() => { void list().catch(() => setMessage('Не удалось получить список копий.')); }, []);
    async function run(action: () => Promise<void>) {
        setBusy(true); setMessage('');
        try { await action(); }
        catch (e) { setMessage(e instanceof Error ? e.message : 'Ошибка операции'); }
        finally { setBusy(false); }
    }
    const goals = () => JSON.parse(localStorage.getItem(key) ?? '{}');
    return <Card><CardHeader><CardTitle>Резервные копии</CardTitle></CardHeader>
        <CardContent className="space-y-3 text-sm">
            <p>Сессии, группы, сохранённые настройки и цели. Файлы не зашифрованы: %APPDATA%\TimeTracker\Backups. Для переноса положите туда файл с исходным именем и обновите список.</p>
            <div className="flex flex-wrap gap-2"><Button disabled={busy} onClick={() => run(async () => {
                const result = await api.post<{id:string}>('/backups', goals());
                setMessage(`Создана копия ${result.id}.json`); await list();
            })}>Создать копию</Button><Button disabled={busy} variant="outline" onClick={() => run(list)}>Обновить список</Button></div>
            <select aria-label="Выбрать копию" disabled={busy} className="theme-select h-10 w-full rounded-lg px-2" value={preview?.id ?? ''} onChange={event => {
                const id = event.target.value; setPreview(undefined);
                if (id) void run(async () => setPreview(await api.get<Preview>(`/backups/${id}`)));
            }}><option value="">Выберите копию для проверки</option>{files.map(f => <option key={f.id} value={f.id}>{date(f.date)} · {f.id}</option>)}</select>
            {preview && <div className="space-y-2"><p>Копия от {date(preview.created)} · Сессий: {preview.count} · Групп: {preview.groups} · Целей: {preview.goals}</p>
                <p>{date(preview.first)} — {date(preview.last)}. Браузеры: {preview.browserFallback ? 'учитывать остальное время по правилам браузеров' : 'учитывать время по правилам сайтов'}.</p>
                <p>После восстановления запись доменов сайтов без правила будет {preview.journalUntrackedDomains ? 'включена' : 'отключена'}.</p>
                <p>Данные текущей базы будут заменены. Путь к базе и автозапуск останутся прежними. Перед заменой создадим копию для отката. После восстановления окно перезагрузится.</p>
                <Button variant="destructive" disabled={busy} onClick={() => run(async () => {
                    const result = await api.post<{goals:unknown; rollback:string}>('/backups/restore', { id: preview.id, digest: preview.digest, currentGoals: goals() });
                    try { localStorage.setItem(key, JSON.stringify(result.goals)); }
                    catch { throw new Error(`База восстановлена, цели не записались. Копия для отката: ${result.rollback}.json. Перезапустите приложение.`); }
                    window.location.reload();
                })}>Подтверждаю замену данных</Button></div>}
            {message && <p role="status" className="break-all">{message}</p>}
        </CardContent></Card>;
}
