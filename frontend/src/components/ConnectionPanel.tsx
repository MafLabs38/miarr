import { useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Connection } from '../api/types';
import { errorMessage } from '../errors';

interface Props {
  botId: number;
  connection: Connection;
  onChange(): void;
}

export function ConnectionPanel({ botId, connection, onChange }: Props) {
  // The code and the password live only here, until they are sent.
  const [value, setValue] = useState('');
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const { state } = connection;
  const needsPassword = state === 'PasswordRequired';

  async function run(action: () => Promise<unknown>) {
    setBusy(true);
    setError(undefined);
    try {
      await action();
      onChange();
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      setBusy(false);
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    const sent = value;
    setValue('');
    void run(() => api.login(botId, sent));
  }

  return (
    <div className="card stack">
      {(state === 'Stopped' || state === 'Error') && (
        <div className="row">
          <button type="button" className="primary" disabled={busy} onClick={() => void run(() => api.connect(botId))}>
            Connecter
          </button>
        </div>
      )}
      {(state === 'CodeRequired' || needsPassword) && (
        <form className="stack" onSubmit={submit}>
          <label>
            {needsPassword ? 'Mot de passe à deux facteurs' : 'Code reçu sur Telegram'}
            <input
              type={needsPassword ? 'password' : 'text'}
              autoComplete="off"
              value={value}
              onChange={(e) => setValue(e.target.value)}
            />
          </label>
          <div className="row">
            <button type="submit" className="primary" disabled={busy || !value}>
              Valider
            </button>
            <button type="button" disabled={busy} onClick={() => void run(() => api.disconnect(botId))}>
              Annuler
            </button>
          </div>
        </form>
      )}
      {state === 'Connected' && (
        <div className="row between">
          <span>{`Connecté en tant que ${connection.displayName} (id ${connection.userId})`}</span>
          <button type="button" disabled={busy} onClick={() => void run(() => api.disconnect(botId))}>
            Déconnecter
          </button>
        </div>
      )}
      {state === 'Connecting' && <span className="muted">Connexion en cours…</span>}
      {connection.error && <div className="alert">{connection.error}</div>}
      {error && <div className="alert">{error}</div>}
    </div>
  );
}
