import { useEffect, useState } from 'react';
import { api } from '@/api/client';

export type Selection = { day: string; groups: string[]; resource?: string };
type Sample = { sampledAt: string | null; resource: string | null; groupId: string; group: string; seconds: number; lastTrackedAt: string | null; pending?: boolean };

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
    const label = offline ? `Нет связи со счётчиком${last ? ` · последняя запись ${last}` : ''}`
        : !sample ? 'Проверяем связь…' : !sample.resource ? 'Нет подходящего правила'
        : sample.pending ? `${sample.resource} · ожидает выбора группы`
        : `${sample.resource.replace(/^website:/, '')} → ${sample.group} · ${sample.seconds < 60 ? `${sample.seconds} с` : `${Math.floor(sample.seconds / 60)} мин`}`;
    return <button className="max-w-[65%] truncate rounded-full border px-3 py-2 text-sm enabled:cursor-pointer enabled:hover:bg-accent" title={label}
        disabled={offline || !sample?.resource || sample.pending} onClick={() => sample?.sampledAt && open({ day: new Date(sample.sampledAt).toLocaleDateString('sv-SE'), groups: [sample.groupId] })}>
        <span className={`mr-2 inline-block size-2 rounded-full ${offline ? 'bg-destructive' : sample?.resource ? 'bg-primary' : 'bg-muted-foreground'}`} />{label}
    </button>;
}
