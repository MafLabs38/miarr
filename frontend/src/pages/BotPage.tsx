import { useState } from 'react';

import { api } from '../api/endpoints';
import type { Bot, BotInput } from '../api/types';
import { AccountTabs } from '../components/AccountTabs';
import { BotForm } from '../components/BotForm';
import { ChatsTab } from '../components/ChatsTab';
import { CommandsTab } from '../components/CommandsTab';
import { ConnectionPanel } from '../components/ConnectionPanel';
import { JobsTab } from '../components/JobsTab';
import { PageTitle } from '../components/PageTitle';
import { SessionsPanel } from '../components/SessionsPanel';
import { StateBadge } from '../components/StateBadge';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';

const TABS = [
  { path: 'connexion', label: 'Connexion' },
  { path: 'commandes', label: 'Commandes' },
  { path: 'jobs', label: 'Jobs' },
  { path: 'chats', label: 'Conversations' },
];

export function BotPage({ id, tab }: { id: number; tab: string }) {
  const bot = useLoad(() => api.bot(id), `bot-${id}`, 2000);
  const personas = useLoad(() => api.personas(), 'personas');
  const accounts = useLoad(() => api.bots(), 'account-tabs', 5000);
  const [editing, setEditing] = useState(false);
  const [error, setError] = useState<string>();
  const data = bot.data;

  if (!data) {
    return bot.error ? <div className="alert">{bot.error}</div> : <p className="muted">Chargement…</p>;
  }

  async function update(input: BotInput) {
    await api.updateBot(id, input);
    setEditing(false);
    await bot.reload();
  }

  async function remove(current: Bot) {
    if (!window.confirm(`Supprimer le bot « ${current.name} », ses commandes et ses jobs ?`)) return;
    try {
      await api.deleteBot(id);
      window.location.hash = '#/bots';
    } catch (cause) {
      setError(errorMessage(cause));
    }
  }

  return (
    <div className="stack">
      <AccountTabs
        bots={accounts.data ?? []}
        activeId={id}
        onSelect={(other) => {
          window.location.hash = `#/bots/${other}/${tab}`;
        }}
      />
      <div className="page-header">
        <div className="row">
          <PageTitle scope="Bot" title={data.name} />
          <StateBadge state={data.connection.state} />
        </div>
        <div className="row">
          <button type="button" onClick={() => setEditing(true)}>
            Modifier
          </button>
          <button type="button" className="danger" onClick={() => void remove(data)}>
            Supprimer
          </button>
        </div>
      </div>
      {error && <div className="alert">{error}</div>}
      {editing && (
        <BotForm initial={data} personas={personas.data ?? []} onSubmit={update} onCancel={() => setEditing(false)} />
      )}
      <nav className="tabs">
        {TABS.map(({ path, label }) => (
          <a key={path} href={`#/bots/${id}/${path}`} className={tab === path ? 'active' : ''}>
            {label}
          </a>
        ))}
      </nav>
      {tab === 'connexion' && (
        <>
          <ConnectionPanel botId={id} connection={data.connection} onChange={() => void bot.reload()} />
          <SessionsPanel bot={data} onChange={() => void bot.reload()} />
        </>
      )}
      {tab === 'commandes' && <CommandsTab bot={data} />}
      {tab === 'jobs' && <JobsTab bot={data} />}
      {tab === 'chats' && <ChatsTab bot={data} />}
    </div>
  );
}
