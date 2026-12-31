import { useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Bot, Command, CommandInput, CommandKind } from '../api/types';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';

const BUILT_IN = ['help', 'ping', 'status', 'persona', 'ask', 'sticker', 'pause', 'resume'];

const KINDS: Record<CommandKind, string> = { text: 'Texte', persona: 'Persona' };

export function CommandsTab({ bot }: { bot: Bot }) {
  const commands = useLoad(() => api.commands(bot.id), `commands-${bot.id}`);
  const [editing, setEditing] = useState<Command>();
  const [formVersion, setFormVersion] = useState(0);
  const [error, setError] = useState<string>();

  async function save(input: CommandInput) {
    if (editing) await api.updateCommand(editing.id, input);
    else await api.createCommand(bot.id, input);
    close();
    await commands.reload();
  }

  async function remove(command: Command) {
    if (!window.confirm(`Supprimer la commande « ${command.name} » ?`)) return;
    try {
      await api.deleteCommand(command.id);
      if (editing?.id === command.id) close();
      await commands.reload();
    } catch (cause) {
      setError(errorMessage(cause));
    }
  }

  // A new key gives an empty form.
  function close() {
    setEditing(undefined);
    setFormVersion((version) => version + 1);
  }

  return (
    <div className="stack">
      <p className="muted">Commandes intégrées : {BUILT_IN.map((name) => bot.commandPrefix + name).join(', ')}</p>
      {(error ?? commands.error) && <div className="alert">{error ?? commands.error}</div>}
      {commands.data?.length === 0 && <div className="empty">Aucune commande personnalisée.</div>}
      {!!commands.data?.length && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Nom</th>
                <th>Type</th>
                <th>Contenu</th>
                <th>Active</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {commands.data.map((command) => (
                <tr key={command.id}>
                  <td>{bot.commandPrefix + command.name}</td>
                  <td>{KINDS[command.kind]}</td>
                  <td>{command.response}</td>
                  <td>{command.enabled ? 'oui' : 'non'}</td>
                  <td>
                    <div className="row">
                      <button type="button" onClick={() => setEditing(command)}>
                        Modifier
                      </button>
                      <button type="button" className="danger" onClick={() => void remove(command)}>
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
      <CommandForm key={editing?.id ?? `new-${formVersion}`} initial={editing} onSubmit={save} onCancel={close} />
    </div>
  );
}

interface FormProps {
  initial?: Command;
  onSubmit(input: CommandInput): Promise<void>;
  onCancel(): void;
}

function CommandForm({ initial, onSubmit, onCancel }: FormProps) {
  const [name, setName] = useState(initial?.name ?? '');
  const [kind, setKind] = useState<CommandKind>(initial?.kind ?? 'text');
  const [response, setResponse] = useState(initial?.response ?? '');
  const [enabled, setEnabled] = useState(initial?.enabled ?? true);
  const [error, setError] = useState<string>();

  async function submit(event: FormEvent) {
    event.preventDefault();
    try {
      await onSubmit({ name, kind, response, enabled });
    } catch (cause) {
      setError(errorMessage(cause));
    }
  }

  return (
    <form className="card stack" onSubmit={(event) => void submit(event)}>
      <h2>{initial ? 'Modifier la commande' : 'Nouvelle commande'}</h2>
      <label>
        Nom
        <input value={name} maxLength={32} onChange={(e) => setName(e.target.value)} />
      </label>
      <label>
        Type
        <select value={kind} onChange={(e) => setKind(e.target.value as CommandKind)}>
          <option value="text">Texte</option>
          <option value="persona">Persona</option>
        </select>
      </label>
      <label>
        Contenu
        <textarea
          value={response}
          placeholder={kind === 'text' ? 'Le texte envoyé' : 'La consigne donnée au persona'}
          onChange={(e) => setResponse(e.target.value)}
        />
      </label>
      <label className="check">
        <input type="checkbox" checked={enabled} onChange={(e) => setEnabled(e.target.checked)} />
        Active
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
