import type { Activity } from '../api/types';
import { formatDate } from '../format';

interface Props {
  items: Activity[];
  /** Given on the page of all the bots: who did what. */
  botName?: (botId: number) => string;
}

export function ActivityTable({ items, botName }: Props) {
  if (items.length === 0) return <div className="empty">Aucune activité.</div>;

  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Date</th>
            {botName && <th>Bot</th>}
            <th>Type</th>
            <th>Résumé</th>
            <th>Erreur</th>
          </tr>
        </thead>
        <tbody>
          {items.map((item) => (
            <tr key={item.id}>
              <td>{formatDate(item.at)}</td>
              {botName && <td>{botName(item.botId)}</td>}
              <td>{item.kind}</td>
              <td>{item.summary}</td>
              <td>
                {!item.success && <span className="badge danger">Échec</span>} {item.error}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
