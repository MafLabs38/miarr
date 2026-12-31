import { useEffect, useRef, useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Bot, Chat, Message } from '../api/types';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';
import { Avatar } from './Avatar';
import { StickerPicker } from './StickerPicker';

interface Props {
  /** The character who reads and writes. */
  bot: Bot;
  chat: Chat;
  /** Telegram user ids of the connected characters. */
  characterIds: number[];
}

const PAGE = 60;
const MAX_MESSAGES = 300;

export function ChatWindow({ bot, chat, characterIds }: Props) {
  // Polled: often enough to follow a conversation, seldom enough for Telegram.
  const [limit, setLimit] = useState(PAGE);
  const [picking, setPicking] = useState(false);
  const messages = useLoad(() => api.messages(bot.id, chat.id, limit), `messages-${bot.id}-${chat.id}-${limit}`, 4000);
  const [text, setText] = useState('');
  const [error, setError] = useState<string>();
  const bottom = useRef<HTMLDivElement>(null);
  const lastId = messages.data?.at(-1)?.id;

  useEffect(() => {
    bottom.current?.scrollIntoView?.({ block: 'nearest' });
  }, [lastId]);

  async function act(action: () => Promise<unknown>) {
    setError(undefined);
    try {
      await action();
    } catch (cause) {
      setError(errorMessage(cause));
    }
    await messages.reload();
  }

  function send(event: FormEvent) {
    event.preventDefault();
    if (!text.trim()) return;
    void act(async () => {
      await api.send(bot.id, chat.id, text);
      setText('');
    });
  }

  const self = bot.connection.userId;

  return (
    <>
      {(error ?? messages.error) && <div className="alert">{error ?? messages.error}</div>}
      <div className="messages">
        {messages.data?.length === 0 && <div className="empty">Aucun message.</div>}
        {(messages.data?.length ?? 0) >= limit && limit < MAX_MESSAGES && (
          <button type="button" className="older" onClick={() => setLimit(limit + PAGE)}>
            Messages plus anciens
          </button>
        )}
        {messages.data?.map((message) => (
          <div key={message.id} className={message.senderId === self ? 'message mine' : 'message'}>
            <Avatar key={message.senderId} src={api.photoUrl(bot.id, message.senderId)} name={message.senderName} />
            <div className="bubble">
              <div className="row">
                <strong>{message.senderName}</strong>
                {characterIds.includes(message.senderId) && <span className="badge ok">personnage</span>}
              </div>
              <Media bot={bot} chat={chat} message={message} />
              {message.text && <div className="text">{message.text}</div>}
              <time className="muted">
                {new Date(message.at).toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' })}
              </time>
            </div>
          </div>
        ))}
        <div ref={bottom} />
      </div>
      {picking && (
        <StickerPicker botId={bot.id} onPick={(stickerId) => void act(() => api.sticker(bot.id, chat.id, stickerId))} />
      )}
      <form className="row composer" onSubmit={send}>
        <input
          value={text}
          onChange={(e) => setText(e.target.value)}
          aria-label="Message"
          placeholder={`Écrire en tant que ${bot.connection.displayName ?? bot.name}`}
        />
        <button type="submit" className="primary">
          Envoyer
        </button>
        <button type="button" aria-expanded={picking} onClick={() => setPicking(!picking)}>
          Stickers
        </button>
        <button type="button" onClick={() => void act(() => api.sticker(bot.id, chat.id))}>
          Au hasard
        </button>
      </form>
    </>
  );
}

function Media({ bot, chat, message }: { bot: Bot; chat: Chat; message: Message }) {
  if (message.media === 'none') return null;
  const src = api.mediaUrl(bot.id, chat.id, message.id);

  if (message.media === 'photo') return <img className="photo" src={src} alt="Photo" loading="lazy" />;
  if (message.media === 'sticker') {
    return <img className="sticker" src={src} alt={`Sticker ${message.label ?? ''}`} loading="lazy" />;
  }
  if (message.media === 'videosticker') return <video className="sticker" src={src} autoPlay loop muted playsInline />;
  return <div className="muted">{message.label ?? 'Pièce jointe'}</div>;
}
