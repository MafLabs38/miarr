import { useState, type FormEvent } from 'react';

import type { Persona, PersonaInput } from '../api/types';
import { errorMessage } from '../errors';

interface Props {
  initial?: Persona;
  onSubmit(input: PersonaInput): Promise<void>;
  onCancel(): void;
  /** Only for an existing persona. */
  onDelete?(): Promise<void>;
}

export function PersonaForm({ initial, onSubmit, onCancel, onDelete }: Props) {
  const [name, setName] = useState(initial?.name ?? '');
  const [systemPrompt, setSystemPrompt] = useState(initial?.systemPrompt ?? '');
  const [model, setModel] = useState(initial?.model ?? '');
  const [temperature, setTemperature] = useState(String(initial?.temperature ?? 0.8));
  const [maxTokens, setMaxTokens] = useState(String(initial?.maxTokens ?? 300));
  const [error, setError] = useState<string>();

  async function run(action: () => Promise<void>) {
    setError(undefined);
    try {
      await action();
    } catch (cause) {
      setError(errorMessage(cause));
    }
  }

  function submit(event: FormEvent) {
    event.preventDefault();
    void run(() =>
      onSubmit({ name, systemPrompt, model, temperature: Number(temperature), maxTokens: Number(maxTokens) }),
    );
  }

  return (
    <form className="card stack" onSubmit={submit}>
      <label>
        Nom
        <input value={name} onChange={(e) => setName(e.target.value)} />
      </label>
      <label>
        Prompt système
        <textarea value={systemPrompt} maxLength={4000} onChange={(e) => setSystemPrompt(e.target.value)} />
      </label>
      <label>
        Modèle
        <input value={model} placeholder="vide = modèle par défaut" onChange={(e) => setModel(e.target.value)} />
      </label>
      <label>
        Température
        <input
          type="number"
          min={0}
          max={2}
          step={0.1}
          value={temperature}
          onChange={(e) => setTemperature(e.target.value)}
        />
      </label>
      <label>
        Tokens max
        <input type="number" min={1} max={4000} value={maxTokens} onChange={(e) => setMaxTokens(e.target.value)} />
      </label>
      {error && <div className="alert">{error}</div>}
      <div className="row">
        <button type="submit" className="primary">
          Enregistrer
        </button>
        <button type="button" onClick={onCancel}>
          Annuler
        </button>
        {onDelete && (
          <button
            type="button"
            className="danger"
            onClick={() => {
              if (window.confirm(`Supprimer le persona « ${initial?.name} » ?`)) void run(onDelete);
            }}
          >
            Supprimer
          </button>
        )}
      </div>
    </form>
  );
}
