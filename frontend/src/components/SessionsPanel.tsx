import { useState } from 'react';

import { api } from '../api/endpoints';
import type { Bot, BotInput } from '../api/types';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';

const when = (value: string | null) =>
  value
    ? `vérifiée le ${new Date(value).toLocaleString('fr-FR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })}`
    : 'pas encore vérifiée';

/** The two Telegram sessions of an account, and the routine that keeps them alive. */
export function SessionsPanel({ bot, onChange }: { bot: Bot; onChange(): void }) {
  const sessions = useLoad(() => api.sessions(bot.id), `sessions-${bot.id}`, 10000);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  const connected = bot.connection.state === 'Connected';
  const hasBackup = sessions.data?.hasBackup ?? bot.hasBackupSession;

  async function run(action: () => Promise<unknown>) {
    setBusy(true);
    setError(undefined);
    try {
      await action();
    } catch (cause) {
      setError(errorMessage(cause));
    }
    await sessions.reload();
    onChange();
    setBusy(false);
  }

  function save(over: Partial<BotInput>) {
    void run(() =>
      api.updateBot(bot.id, {
        name: bot.name,
        phoneNumber: bot.phoneNumber,
        apiId: bot.apiId,
        apiHash: '', // keeps the stored one
        personaId: bot.personaId,
        commandPrefix: bot.commandPrefix,
        adminIds: bot.adminIds,
        autoConnect: bot.autoConnect,
        keepBackup: bot.keepBackup,
        ...over,
      }),
    );
  }

  let backupState = <span className="badge warning">pas encore créée</span>;
  if (!bot.keepBackup) backupState = <span className="badge">désactivée</span>;
  else if (hasBackup) backupState = <span className="badge ok">prête</span>;

  return (
    <div className="card stack">
      <h2>Sessions Telegram</h2>
      <div className="row">
        <strong>Session principale</strong>
        <span className={connected ? 'badge ok' : 'badge'}>{connected ? 'active' : 'inactive'}</span>
        <span className="muted">{when(sessions.data?.checkedAt ?? null)}</span>
      </div>
      <div className="row">
        <strong>Session de secours</strong>
        {backupState}
        {hasBackup && <span className="muted">{when(sessions.data?.backupCheckedAt ?? null)}</span>}
      </div>
      <span className="muted">
        La session principale est vérifiée toutes les 30 secondes, celle de secours une fois par jour. Si Telegram ferme
        l’une, l’autre reçoit le code et Miarr la rouvre. Le détail est dans <a href="#/activity">Activité</a>.
      </span>
      <label className="check">
        <input
          type="checkbox"
          checked={bot.keepBackup}
          disabled={busy}
          onChange={(e) => save({ keepBackup: e.target.checked })}
        />
        Garder une session de secours
      </label>
      {!bot.keepBackup && (
        <span className="muted">
          L’ancien appareil reste dans la liste « Appareils » de Telegram : ferme-le là-bas si tu veux.
        </span>
      )}
      <label className="check">
        <input
          type="checkbox"
          checked={bot.autoConnect}
          disabled={busy}
          onChange={(e) => save({ autoConnect: e.target.checked })}
        />
        Se reconnecter au démarrage
      </label>
      {(error ?? sessions.error) && <div className="alert">{error ?? sessions.error}</div>}
      <div className="row">
        <button type="button" disabled={busy || !connected} onClick={() => void run(() => api.checkSessions(bot.id))}>
          Vérifier maintenant
        </button>
      </div>
    </div>
  );
}
