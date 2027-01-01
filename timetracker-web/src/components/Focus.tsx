import { useEffect, useState } from 'react';
import { api } from '@/api/client';

export type Selection = { day: string; groups: (string | null)[]; resource?: string };
type Sample = { sampledAt: string | null; resource: string | null; groupId: string | null; group: string | null; seconds: number; lastTrackedAt: string | null; pending?: boolean };

export function Focus({ open }: { open: (selection: Selection) => void }) {
    const [sample, setSample] = useState<Sample>();
    const [offline, setOffline] = useState(false);
    useEffect(() => {
        let alive = true;
        let timer: number;
        async function poll() {
            try {
                const next = await api.get<Sample>('/sessions/status', AbortSignal.timeout(4000));
                if (alive) {
                    setSample(next);
                    setOffline(!next.sampledAt || Math.abs(Date.now() - Date.parse(next.sampledAt)) > 5000);
                }
            } catch { if (alive) setOffline(true); }
            if (alive) timer = window.setTimeout(poll, 2000);
        }
        void poll();
        return () => { alive = false; clearTimeout(timer); };
    }, []);
    const last = sample?.lastTrackedAt && new Date(sample.lastTrackedAt).toLocaleTimeString('ru-RU');
    const selection = !offline && sample?.sampledAt && sample.resource && !sample.pending
        ? {
            day: new Date(sample.sampledAt).toLocaleDateString('sv-SE'),
            groups: [sample.groupId],
            resource: sample.groupId === null ? sample.resource : undefined,
        }
        : null;
    const label = offline ? `Нет связи со счётчиком${last ? ` · последняя запись ${last}` : ''}`
        : !sample ? 'Проверяем связь…' : !sample.resource ? 'Нет подходящего правила'
        : sample.pending ? `${sample.resource} · ожидает выбора группы`
        : `${sample.resource.replace(/^website:/, '')} → ${sample.group ?? "Без группы"} · ${sample.seconds < 60 ? `${sample.seconds} с` : `${Math.floor(sample.seconds / 60)} мин`}`;
    return <button className="max-w-[65%] truncate rounded-full border px-3 py-2 text-sm enabled:cursor-pointer enabled:hover:bg-accent" title={selection ? `${label} · Открыть сессии` : label}
        disabled={!selection} onClick={() => selection && open(selection)}>
        <span className={`mr-2 inline-block size-2 rounded-full ${offline ? 'bg-destructive' : sample?.resource ? 'bg-primary' : 'bg-muted-foreground'}`} />{label}
    </button>;
}
