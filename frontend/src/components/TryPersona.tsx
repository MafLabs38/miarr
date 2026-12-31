import { useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Persona } from '../api/types';
import { errorMessage } from '../errors';

interface Line {
  mine: boolean;
  text: string;
}

export function TryPersona({ persona }: { persona: Persona }) {
  const [message, setMessage] = useState('');
  const [lines, setLines] = useState<Line[]>([]);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const sent = message;
    setBusy(true);
    setError(undefined);
    try {
      const { reply } = await api.tryPersona(persona.id, sent);
      setLines((previous) => [...previous, { mine: true, text: sent }, { mine: false, text: reply }]);
      setMessage('');
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="card stack" onSubmit={(event) => void submit(event)}>
      <h2>Essayer {persona.name}</h2>
      {lines.map((line, index) => (
        <div key={index} className={line.mine ? 'bubble right' : 'bubble'}>
          {line.text}
        </div>
      ))}
      <label>
        Message
        <input value={message} maxLength={2000} onChange={(e) => setMessage(e.target.value)} />
      </label>
      {error && <div className="alert">{error}</div>}
      <div className="row">
        <button type="submit" disabled={busy || !message.trim()}>
          Essayer
        </button>
        {busy && <span className="muted">Réflexion…</span>}
      </div>
    </form>
  );
}
