import { useEffect, useState } from "react";
import { api } from "@/api/client";
import { groupsApi } from "@/api/endpoints";
import type { Group } from "@/api/types";
import { Button } from "@/components/ui/button";

type PendingApplication = { processName: string };

export function NewApplications({ openGroups, onAssigned }: { openGroups: () => void; onAssigned: () => void }) {
  const [queue, setQueue] = useState<PendingApplication[]>([]);
  const [groups, setGroups] = useState<Group[]>([]);
  const [revision, setRevision] = useState(0);

  useEffect(() => {
    let alive = true;
    let timer: number;
    async function poll() {
      try {
        const pending = await api.get<PendingApplication[]>("/applications/pending", AbortSignal.timeout(4000));
        if (alive) setQueue(pending);
        if (alive && pending.length) {
          const available = await groupsApi.getAll(AbortSignal.timeout(4000));
          if (alive) setGroups(available);
        }
      } catch {
        // Keep the last successful response while the local API restarts.
      }
      if (alive) timer = window.setTimeout(poll, 2000);
    }
    void poll();
    return () => { alive = false; clearTimeout(timer); };
  }, [revision]);

  const app = queue[0];
  if (!app) return null;

  return <ApplicationPrompt
    key={app.processName}
    processName={app.processName}
    groups={groups}
    openGroups={openGroups}
    onResolved={(groupId) => {
      setQueue((current) => current.filter((entry) => entry.processName !== app.processName));
      setRevision((value) => value + 1);
      if (groupId) onAssigned();
    }}
  />;
}

function ApplicationPrompt({ processName, groups, openGroups, onResolved }: {
  processName: string;
  groups: Group[];
  openGroups: () => void;
  onResolved: (groupId: string | null) => void;
}) {
  const [selected, setSelected] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const groupId = groups.some((group) => group.id === selected) ? selected : "";

  async function decide(destination: string | null) {
    setBusy(true);
    setError("");
    try {
      await api.post<void>("/applications/decision", { processName, groupId: destination });
      onResolved(destination);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : "Не удалось сохранить выбор.");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="mx-auto max-w-6xl px-6 pt-6">
      <section aria-labelledby="new-app-title" className="rounded-xl border border-border bg-card p-4 text-card-foreground">
        <h2 id="new-app-title" className="text-sm font-semibold [overflow-wrap:anywhere]" aria-live="polite">
          Новое приложение · {processName}
        </h2>
        <p className="mt-1 text-sm text-muted-foreground">
          Выберите группу, чтобы добавить накопленное время. «Не отслеживать» удалит это время из текущей базы.
          В ранее созданных резервных копиях оно может сохраниться.
        </p>
        <div className="mt-3 flex flex-wrap items-center gap-2">
          {groups.length > 0 ? (
            <>
              <select
                aria-label="Группа для нового приложения"
                className="h-9 min-w-0 max-w-full rounded-lg border border-input bg-background px-2 text-sm text-foreground"
                disabled={busy}
                value={groupId}
                onChange={(event) => setSelected(event.target.value)}
              >
                <option value="">Выберите группу</option>
                {groups.map((group) => <option key={group.id} value={group.id}>{group.name}</option>)}
              </select>
              <Button disabled={busy || !groupId} onClick={() => void decide(groupId)}>Добавить в группу</Button>
            </>
          ) : (
            <Button variant="outline" disabled={busy} onClick={openGroups}>Открыть группы</Button>
          )}
          <Button variant="ghost" disabled={busy} onClick={() => void decide(null)}>Не отслеживать</Button>
        </div>
        {error && <p role="alert" className="mt-2 text-sm text-destructive">{error}</p>}
      </section>
    </div>
  );
}
