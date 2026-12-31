import { useState } from 'react';

import { api } from '../api/endpoints';
import { ActivityTable } from '../components/ActivityTable';
import { useLoad } from '../hooks';
import { PageTitle } from '../components/PageTitle';

export function ActivityPage() {
  const [botId, setBotId] = useState<number>();
  const bots = useLoad(() => api.bots(), 'bots');
  const activity = useLoad(() => api.activity(botId), `activity-${botId ?? 'all'}`, 5000);

  return (
    <div className="stack">
      <div className="page-header">
        <PageTitle scope="Système" title="Activité" />
        <label>
          Bot
          <select value={botId ?? ''} onChange={(e) => setBotId(Number(e.target.value) || undefined)}>
            <option value="">Tous</option>
            {bots.data?.map((bot) => (
              <option key={bot.id} value={bot.id}>
                {bot.name}
              </option>
            ))}
          </select>
        </label>
      </div>
      {activity.error && <div className="alert">{activity.error}</div>}
      {activity.data && (
        <ActivityTable
          items={activity.data}
          botName={(id) => bots.data?.find((bot) => bot.id === id)?.name ?? String(id)}
        />
      )}
    </div>
  );
}
