import { api } from '../api/endpoints';
import type { Bot } from '../api/types';
import { Avatar } from './Avatar';
import { StateBadge } from './StateBadge';

interface Props {
  bots: Bot[];
  activeId: number;
  onSelect(id: number): void;
}

/** One tab per account, to switch without going back to the list. */
export function AccountTabs({ bots, activeId, onSelect }: Props) {
  return (
    <div className="accounts" role="group" aria-label="Comptes">
      {bots.map((bot) => {
        const userId = bot.connection.state === 'Connected' ? bot.connection.userId : null;
        const src = userId ? api.photoUrl(bot.id, userId) : '';
        return (
          <button
            key={bot.id}
            type="button"
            className={bot.id === activeId ? 'account active' : 'account'}
            aria-pressed={bot.id === activeId}
            onClick={() => onSelect(bot.id)}
          >
            <Avatar key={src} src={src} name={bot.name} />
            <span>{bot.connection.displayName ?? bot.name}</span>
            <StateBadge state={bot.connection.state} />
          </button>
        );
      })}
    </div>
  );
}
