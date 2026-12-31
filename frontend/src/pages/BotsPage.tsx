import { useState } from 'react';

import { api } from '../api/endpoints';
import type { BotInput } from '../api/types';
import { BotForm } from '../components/BotForm';
import { StateBadge } from '../components/StateBadge';
import { useLoad } from '../hooks';
import { PageTitle } from '../components/PageTitle';

export function BotsPage() {
  const bots = useLoad(() => api.bots(), 'bots', 3000);
  const personas = useLoad(() => api.personas(), 'personas');
  const [adding, setAdding] = useState(false);

  async function create(input: BotInput) {
    await api.createBot(input);
    setAdding(false);
    await bots.reload();
  }

  return (
    <div className="stack">
      <div className="page-header">
        <PageTitle scope="Telegram" title="Bots" />
        <button type="button" className="primary" onClick={() => setAdding(true)}>
          Ajouter un bot
        </button>
      </div>
      {bots.error && <div className="alert">{bots.error}</div>}
      {adding && <BotForm personas={personas.data ?? []} onSubmit={create} onCancel={() => setAdding(false)} />}
      {bots.data?.length === 0 && <div className="empty">Aucun bot pour le moment.</div>}
      <div className="grid">
        {bots.data?.map((bot) => (
          <a key={bot.id} className="card" href={`#/bots/${bot.id}`}>
            <h2>{bot.name}</h2>
            <div>{bot.phoneNumber}</div>
            <div className="muted">{bot.personaName ?? 'Sans persona'}</div>
            <StateBadge state={bot.connection.state} />
          </a>
        ))}
      </div>
    </div>
  );
}
