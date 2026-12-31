import { useState } from 'react';

import { api } from '../api/endpoints';
import type { Persona, PersonaInput } from '../api/types';
import { PersonaForm } from '../components/PersonaForm';
import { Simulation } from '../components/Simulation';
import { TryPersona } from '../components/TryPersona';
import { useLoad } from '../hooks';
import { PageTitle } from '../components/PageTitle';

export function PersonasPage() {
  const personas = useLoad(() => api.personas(), 'personas');
  // undefined: nothing open, 'new': the empty form.
  const [open, setOpen] = useState<Persona | 'new'>();
  const current = open === 'new' ? undefined : open;

  async function done() {
    setOpen(undefined);
    await personas.reload();
  }

  async function save(input: PersonaInput) {
    if (current) await api.updatePersona(current.id, input);
    else await api.createPersona(input);
    await done();
  }

  async function remove(persona: Persona) {
    await api.deletePersona(persona.id);
    await done();
  }

  return (
    <div className="stack">
      <div className="page-header">
        <PageTitle scope="Intelligence" title="Personas" />
        <button type="button" className="primary" onClick={() => setOpen('new')}>
          Nouveau persona
        </button>
      </div>
      {personas.error && <div className="alert">{personas.error}</div>}
      {open && (
        <PersonaForm
          key={current?.id ?? 'new'}
          initial={current}
          onSubmit={save}
          onCancel={() => setOpen(undefined)}
          onDelete={current && (() => remove(current))}
        />
      )}
      {current && <TryPersona key={current.id} persona={current} />}
      <div className="grid">
        {personas.data?.map((persona) => (
          <button key={persona.id} type="button" className="card stack" onClick={() => setOpen(persona)}>
            <strong>{persona.name}</strong>
            <span className="muted">{persona.systemPrompt.slice(0, 100)}</span>
          </button>
        ))}
      </div>
      {!!personas.data?.length && <Simulation personas={personas.data} />}
    </div>
  );
}
