import { useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Persona, SimulationTurn } from '../api/types';
import { errorMessage } from '../errors';

export function Simulation({ personas }: { personas: Persona[] }) {
  const [first, setFirst] = useState<number>();
  const [second, setSecond] = useState<number>();
  const [opening, setOpening] = useState('');
  const [rounds, setRounds] = useState('2');
  const [turns, setTurns] = useState<SimulationTurn[]>([]);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  // Until the user chooses, the first two personas.
  const firstId = first ?? personas[0]?.id;
  const secondId = second ?? (personas[1] ?? personas[0])?.id;

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (firstId === undefined || secondId === undefined) return;
    setBusy(true);
    setError(undefined);
    setTurns([]);
    try {
      setTurns((await api.simulate(firstId, secondId, opening, Number(rounds))).turns);
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      setBusy(false);
    }
  }

  const options = personas.map((persona) => (
    <option key={persona.id} value={persona.id}>
      {persona.name}
    </option>
  ));

  return (
    <form className="card stack" onSubmit={(event) => void submit(event)}>
      <h2>Faire discuter deux personas</h2>
      <label>
        Persona 1
        <select value={firstId ?? ''} onChange={(e) => setFirst(Number(e.target.value))}>
          {options}
        </select>
      </label>
      <label>
        Persona 2
        <select value={secondId ?? ''} onChange={(e) => setSecond(Number(e.target.value))}>
          {options}
        </select>
      </label>
      <label>
        Phrase d’ouverture
        <input value={opening} maxLength={2000} onChange={(e) => setOpening(e.target.value)} />
      </label>
      <label>
        Tours
        <input type="number" min={1} max={5} value={rounds} onChange={(e) => setRounds(e.target.value)} />
      </label>
      {error && <div className="alert">{error}</div>}
      <div className="row">
        <button type="submit" disabled={busy || !opening.trim()}>
          Simuler
        </button>
        {busy && <span className="muted">Ils réfléchissent…</span>}
      </div>
      {turns.map((turn, index) => (
        <div key={index} className={index % 2 ? 'bubble right' : 'bubble'}>
          <strong>{turn.personaName}</strong>
          <div>{turn.text}</div>
        </div>
      ))}
    </form>
  );
}
