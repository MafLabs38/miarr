import { useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Bot, Chat, Job, JobInput, JobKind } from '../api/types';
import { errorMessage } from '../errors';
import { formatDate } from '../format';
import { useLoad } from '../hooks';

const KINDS: Record<JobKind, string> = { persona_reply: 'Réponse du persona', sticker: 'Sticker' };

export function JobsTab({ bot }: { bot: Bot }) {
  const connected = bot.connection.state === 'Connected';
  const jobs = useLoad(() => api.jobs(bot.id), `jobs-${bot.id}`, 5000);
  const chats = useLoad(
    () => (connected ? api.chats(bot.id) : Promise.resolve<Chat[]>([])),
    `chats-${bot.id}-${connected}`,
  );
  const [editing, setEditing] = useState<Job>();
  const [formVersion, setFormVersion] = useState(0);
  const [error, setError] = useState<string>();

  async function act(action: () => Promise<unknown>) {
    setError(undefined);
    try {
      await action();
    } catch (cause) {
      setError(errorMessage(cause));
    }
    await jobs.reload();
  }

  async function save(input: JobInput) {
    if (editing) await api.updateJob(editing.id, input);
    else await api.createJob(bot.id, input);
    close();
    await jobs.reload();
  }

  function remove(job: Job) {
    if (!window.confirm('Supprimer ce job ?')) return;
    if (editing?.id === job.id) close();
    void act(() => api.deleteJob(job.id));
  }

  // A new key gives an empty form.
  function close() {
    setEditing(undefined);
    setFormVersion((version) => version + 1);
  }

  const title = (chatId: number) => chats.data?.find((chat) => chat.id === chatId)?.title ?? String(chatId);

  return (
    <div className="stack">
      {(error ?? jobs.error) && <div className="alert">{error ?? jobs.error}</div>}
      {jobs.data?.length === 0 && <div className="empty">Aucun job.</div>}
      {!!jobs.data?.length && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Type</th>
                <th>Conversation</th>
                <th>Fréquence</th>
                <th>Actif</th>
                <th>Prochaine</th>
                <th>Dernière</th>
                <th>Erreur</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {jobs.data.map((job) => (
                <tr key={job.id}>
                  <td>{KINDS[job.kind]}</td>
                  <td>{title(job.chatId)}</td>
                  <td>{`toutes les ${job.minMinutes}–${job.maxMinutes} min`}</td>
                  <td>{job.enabled ? 'oui' : 'non'}</td>
                  <td>{formatDate(job.nextRunAt)}</td>
                  <td>{formatDate(job.lastRunAt)}</td>
                  <td>{job.lastError ?? '—'}</td>
                  <td>
                    <div className="row">
                      <button type="button" onClick={() => void act(() => api.runJob(job.id))}>
                        Lancer maintenant
                      </button>
                      <button type="button" onClick={() => setEditing(job)}>
                        Modifier
                      </button>
                      <button type="button" className="danger" onClick={() => remove(job)}>
                        Supprimer
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <JobForm
        key={editing?.id ?? `new-${formVersion}`}
        initial={editing}
        chats={connected ? chats.data : undefined}
        onSubmit={save}
        onCancel={close}
      />
    </div>
  );
}

interface FormProps {
  initial?: Job;
  /** Absent when the bot is not connected: the chat id is then typed. */
  chats?: Chat[];
  onSubmit(input: JobInput): Promise<void>;
  onCancel(): void;
}

function JobForm({ initial, chats, onSubmit, onCancel }: FormProps) {
  const [kind, setKind] = useState<JobKind>(initial?.kind ?? 'persona_reply');
  const [chatId, setChatId] = useState(initial ? String(initial.chatId) : '');
  const [minMinutes, setMinMinutes] = useState(String(initial?.minMinutes ?? 30));
  const [maxMinutes, setMaxMinutes] = useState(String(initial?.maxMinutes ?? 60));
  const [minLength, setMinLength] = useState(String(initial?.minMessageLength ?? 10));
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);
  const [error, setError] = useState<string>();

  async function submit(event: FormEvent) {
    event.preventDefault();
    try {
      await onSubmit({
        kind,
        chatId: Number(chatId),
        minMinutes: Number(minMinutes),
        maxMinutes: Number(maxMinutes),
        minMessageLength: Number(minLength),
        enabled,
      });
    } catch (cause) {
      setError(errorMessage(cause));
    }
  }

  return (
    <form className="card stack" onSubmit={(event) => void submit(event)}>
      <h2>{initial ? 'Modifier le job' : 'Nouveau job'}</h2>
      <label>
        Type
        <select value={kind} onChange={(e) => setKind(e.target.value as JobKind)}>
          <option value="persona_reply">Réponse du persona</option>
          <option value="sticker">Sticker</option>
        </select>
      </label>
      <label>
        Conversation
        {chats ? (
          <select value={chatId} onChange={(e) => setChatId(e.target.value)}>
            <option value="">choisir…</option>
            {chats.map((chat) => (
              <option key={chat.id} value={chat.id}>
                {chat.title}
              </option>
            ))}
          </select>
        ) : (
          <input type="number" value={chatId} placeholder="id du chat" onChange={(e) => setChatId(e.target.value)} />
        )}
      </label>
      <label>
        Min (minutes)
        <input type="number" min={1} value={minMinutes} onChange={(e) => setMinMinutes(e.target.value)} />
      </label>
      <label>
        Max (minutes)
        <input type="number" min={1} value={maxMinutes} onChange={(e) => setMaxMinutes(e.target.value)} />
      </label>
      {kind === 'persona_reply' && (
        <label>
          Longueur minimale
          <input type="number" min={0} value={minLength} onChange={(e) => setMinLength(e.target.value)} />
        </label>
      )}
      <label className="check">
        <input type="checkbox" checked={enabled} onChange={(e) => setEnabled(e.target.checked)} />
        Actif
      </label>
      {error && <div className="alert">{error}</div>}
      <div className="row">
        <button type="submit" className="primary">
          {initial ? 'Enregistrer' : 'Ajouter'}
        </button>
        {initial && (
          <button type="button" onClick={onCancel}>
            Annuler
          </button>
        )}
      </div>
    </form>
  );
}
