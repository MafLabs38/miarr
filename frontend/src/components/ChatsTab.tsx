import { useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Bot, Chat } from '../api/types';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';

const KINDS: Record<Chat['kind'], string> = { User: 'Privé', Group: 'Groupe', Channel: 'Canal' };

export function ChatsTab({ bot }: { bot: Bot }) {
  return bot.connection.state === 'Connected' ? (
    <ConnectedChats botId={bot.id} />
  ) : (
    <p className="muted">Connecte le bot pour voir ses conversations.</p>
  );
}

function ConnectedChats({ botId }: { botId: number }) {
  const chats = useLoad(() => api.chats(botId), `chats-${botId}`);
  const [search, setSearch] = useState('');
  const [chat, setChat] = useState<Chat>();
  const needle = search.trim().toLowerCase();
  const shown = chats.data?.filter((c) => c.title.toLowerCase().includes(needle));

  return (
    <div className="stack">
      <label>
        Rechercher
        <input value={search} onChange={(e) => setSearch(e.target.value)} />
      </label>
      {chats.error && <div className="alert">{chats.error}</div>}
      {!chats.data && !chats.error && <p className="muted">Chargement…</p>}
      {shown?.length === 0 && <div className="empty">Aucune conversation.</div>}
      {chat && <Composer key={chat.id} botId={botId} chat={chat} />}
      {!!shown?.length && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Titre</th>
                <th>Type</th>
                <th>Identifiant</th>
              </tr>
            </thead>
            <tbody>
              {shown.map((item) => (
                <tr key={item.id}>
                  <td>
                    <button type="button" onClick={() => setChat(item)}>
                      {item.title}
                    </button>
                  </td>
                  <td>{KINDS[item.kind]}</td>
                  <td>
                    <div className="row">
                      {item.id}
                      <button type="button" onClick={() => void navigator.clipboard.writeText(String(item.id))}>
                        Copier
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

function Composer({ botId, chat }: { botId: number; chat: Chat }) {
  const [text, setText] = useState('');
  const [error, setError] = useState<string>();
  const [done, setDone] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function run(action: () => Promise<void>, success: string) {
    setBusy(true);
    setError(undefined);
    setDone(undefined);
    try {
      await action();
      setDone(success);
    } catch (cause) {
      setError(errorMessage(cause));
    } finally {
      setBusy(false);
    }
  }

  function send(event: FormEvent) {
    event.preventDefault();
    void run(async () => {
      await api.send(botId, chat.id, text);
      setText('');
    }, 'Message envoyé.');
  }

  return (
    <form className="card stack" onSubmit={send}>
      <h2>{chat.title}</h2>
      <label>
        Message
        <textarea value={text} maxLength={4096} onChange={(e) => setText(e.target.value)} />
      </label>
      {error && <div className="alert">{error}</div>}
      {done && <span className="muted">{done}</span>}
      <div className="row">
        <button type="submit" className="primary" disabled={busy || !text.trim()}>
          Envoyer
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={() => void run(() => api.sticker(botId, chat.id), 'Sticker envoyé.')}
        >
          Envoyer un sticker
        </button>
      </div>
    </form>
  );
}
