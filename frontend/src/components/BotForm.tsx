import { useState, type FormEvent } from 'react';

import type { Bot, BotInput, Persona } from '../api/types';
import { errorMessage } from '../errors';

interface Props {
  initial?: Bot;
  personas: Persona[];
  onSubmit(input: BotInput): Promise<void>;
  onCancel(): void;
}

export function BotForm({ initial, personas, onSubmit, onCancel }: Props) {
  const [name, setName] = useState(initial?.name ?? '');
  const [phoneNumber, setPhoneNumber] = useState(initial?.phoneNumber ?? '');
  const [apiId, setApiId] = useState(initial ? String(initial.apiId) : '');
  const [apiHash, setApiHash] = useState('');
  const [personaId, setPersonaId] = useState(initial?.personaId ? String(initial.personaId) : '');
  const [commandPrefix, setCommandPrefix] = useState(initial?.commandPrefix ?? '/');
  const [adminIds, setAdminIds] = useState(initial?.adminIds.join(', ') ?? '');
  const [autoConnect, setAutoConnect] = useState(initial?.autoConnect ?? false);
  const [error, setError] = useState<string>();
  const [saving, setSaving] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const ids = adminIds
      .split(',')
      .map((value) => value.trim())
      .filter(Boolean)
      .map(Number);
    if (ids.some((id) => !Number.isSafeInteger(id) || id <= 0)) {
      setError('Les administrateurs sont des identifiants numériques, séparés par des virgules.');
      return;
    }

    setSaving(true);
    try {
      await onSubmit({
        name,
        phoneNumber: phoneNumber.replace(/\s/g, ''),
        apiId: Number(apiId),
        apiHash: apiHash.trim(),
        personaId: personaId ? Number(personaId) : null,
        commandPrefix,
        adminIds: ids,
        autoConnect,
        keepBackup: initial?.keepBackup ?? true,
      });
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      setSaving(false);
    }
  }

  return (
    <form className="card stack" onSubmit={(event) => void submit(event)}>
      <label>
        Nom
        <input value={name} onChange={(e) => setName(e.target.value)} />
      </label>
      <label>
        Téléphone
        <input value={phoneNumber} placeholder="+33…" onChange={(e) => setPhoneNumber(e.target.value)} />
      </label>
      <label>
        API ID
        <input type="number" value={apiId} onChange={(e) => setApiId(e.target.value)} />
      </label>
      <label>
        API hash
        <input
          type="password"
          autoComplete="off"
          value={apiHash}
          placeholder={initial ? 'laisser vide pour garder' : ''}
          onChange={(e) => setApiHash(e.target.value)}
        />
      </label>
      <span className="muted">API ID et hash : my.telegram.org → API development tools</span>
      <label>
        Persona
        <select value={personaId} onChange={(e) => setPersonaId(e.target.value)}>
          <option value="">aucun</option>
          {personas.map((persona) => (
            <option key={persona.id} value={persona.id}>
              {persona.name}
            </option>
          ))}
        </select>
      </label>
      <label>
        Préfixe des commandes
        <input value={commandPrefix} maxLength={3} onChange={(e) => setCommandPrefix(e.target.value)} />
      </label>
      <label>
        Administrateurs
        <input value={adminIds} placeholder="ids Telegram : 555, 777" onChange={(e) => setAdminIds(e.target.value)} />
      </label>
      <label className="check">
        <input type="checkbox" checked={autoConnect} onChange={(e) => setAutoConnect(e.target.checked)} />
        Connexion automatique
      </label>
      {error && <div className="alert">{error}</div>}
      <div className="row">
        <button type="submit" className="primary" disabled={saving}>
          Enregistrer
        </button>
        <button type="button" onClick={onCancel}>
          Annuler
        </button>
      </div>
    </form>
  );
}
