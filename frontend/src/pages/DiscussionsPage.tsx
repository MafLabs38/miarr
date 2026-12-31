import { useState } from 'react';

import { api } from '../api/endpoints';
import type { Bot, Chat } from '../api/types';
import { AccountTabs } from '../components/AccountTabs';
import { Avatar } from '../components/Avatar';
import { ChatWindow } from '../components/ChatWindow';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';
import { PageTitle } from '../components/PageTitle';

const KINDS: Record<Chat['kind'], string> = { User: 'Privé', Group: 'Groupe', Channel: 'Canal' };

/** The time for today, else the day: as a chat list shows it. */
function shortDate(value: string) {
  const date = new Date(value);
  return date.toDateString() === new Date().toDateString()
    ? date.toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' })
    : date.toLocaleDateString('fr-FR', { day: '2-digit', month: '2-digit' });
}

/** `initialChatId` comes from "#/chats/3001": a direct link to a chat. */
export function DiscussionsPage({ initialChatId }: { initialChatId?: number }) {
  const bots = useLoad(() => api.bots(), 'discussion-bots', 5000);
  const connected = bots.data?.filter((bot) => bot.connection.state === 'Connected') ?? [];
  const [botId, setBotId] = useState<number>();
  const bot = connected.find((candidate) => candidate.id === botId) ?? connected[0];

  return (
    <div className="stack">
      <div className="page-header">
        <PageTitle scope="Telegram" title="Discussions" />
      </div>
      {bots.error && <div className="alert">{bots.error}</div>}
      {bots.data && connected.length === 0 && (
        <div className="empty">
          Connecte d’abord un personnage (page <a href="#/bots">Bots</a>).
        </div>
      )}
      {bot && (
        <>
          <AccountTabs bots={connected} activeId={bot.id} onSelect={setBotId} />
          <Account key={bot.id} bot={bot} characters={connected} initialChatId={initialChatId} />
        </>
      )}
    </div>
  );
}

/** The chats of one character, and the one that is open. */
function Account({ bot, characters, initialChatId }: { bot: Bot; characters: Bot[]; initialChatId?: number }) {
  // Refreshed seldom: Telegram limits how often the chats can be asked for.
  const chats = useLoad(() => api.chats(bot.id), `discussion-chats-${bot.id}`, 20000);
  const aquariums = useLoad(() => api.aquariums(), 'discussion-aquariums', 5000);
  const [chatId, setChatId] = useState(initialChatId);
  const [filter, setFilter] = useState('');
  const [error, setError] = useState<string>();
  const chat = chats.data?.find((candidate) => candidate.id === chatId);
  const shown = chats.data?.filter((candidate) => candidate.title.toLowerCase().includes(filter.toLowerCase()));
  const here = aquariums.data?.filter((aquarium) => aquarium.chatId === chatId) ?? [];
  const characterIds = characters.map((character) => character.connection.userId ?? 0);

  async function toggle(id: number) {
    setError(undefined);
    const aquarium = here.find((candidate) => candidate.id === id);
    if (!aquarium) return;
    try {
      await api.updateAquarium(id, { ...aquarium, enabled: !aquarium.enabled });
    } catch (cause) {
      setError(errorMessage(cause));
    }
    await aquariums.reload();
  }

  return (
    <div className="chat">
      <aside className="chat-list card">
        <div className="row">
          <input
            value={filter}
            onChange={(e) => setFilter(e.target.value)}
            aria-label="Chercher"
            placeholder="Chercher"
          />
          <button type="button" onClick={() => void chats.reload()}>
            Actualiser
          </button>
        </div>
        {chats.error && <div className="alert">{chats.error}</div>}
        {shown?.map((candidate) => (
          <button
            key={candidate.id}
            type="button"
            className={candidate.id === chatId ? 'nav-item active' : 'nav-item'}
            onClick={() => setChatId(candidate.id)}
          >
            <Avatar src={api.photoUrl(bot.id, candidate.id)} name={candidate.title} />
            <span className="summary">
              <span className="line">
                <span className="title">{candidate.title}</span>
                {candidate.lastAt && <time>{shortDate(candidate.lastAt)}</time>}
              </span>
              <span className="line">
                <span className="preview">{candidate.preview ?? KINDS[candidate.kind]}</span>
                {candidate.unread > 0 && <span className="unread">{candidate.unread}</span>}
              </span>
            </span>
          </button>
        ))}
      </aside>
      <section className="chat-window card">
        {!chat && <div className="empty">Choisis une discussion.</div>}
        {chat && (
          <>
            <div className="row between">
              <h2>{chat.title}</h2>
              <div className="row">
                {here.map((aquarium) => (
                  <button key={aquarium.id} type="button" onClick={() => void toggle(aquarium.id)}>
                    {aquarium.enabled ? 'Arrêter' : 'Démarrer'} « {aquarium.name} »
                  </button>
                ))}
                {here.length === 0 && chat.kind === 'Group' && <a href="#/aquarium">Créer un aquarium</a>}
              </div>
            </div>
            {error && <div className="alert">{error}</div>}
            <ChatWindow key={chat.id} bot={bot} chat={chat} characterIds={characterIds} />
          </>
        )}
      </section>
    </div>
  );
}
