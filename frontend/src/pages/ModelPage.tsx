import { useState } from 'react';

import { api } from '../api/endpoints';
import type { ModelState } from '../api/types';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';
import { PageTitle } from '../components/PageTitle';

const STATES: Record<ModelState, { label: string; tone: string }> = {
  loaded: { label: 'Démarré', tone: 'badge ok' },
  loading: { label: 'Démarrage…', tone: 'badge warning' },
  sleeping: { label: 'En veille (mémoire libérée)', tone: 'badge warning' },
  unloaded: { label: 'Arrêté', tone: 'badge' },
};

export function ModelPage() {
  const models = useLoad(() => api.models(), 'models', 3000);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function act(action: () => Promise<unknown>) {
    setError(undefined);
    setBusy(true);
    try {
      await action();
    } catch (cause) {
      setError(errorMessage(cause));
    }
    await models.reload();
    setBusy(false);
  }

  return (
    <div className="stack">
      <div className="page-header">
        <PageTitle scope="Système" title="Modèle" />
      </div>
      {(error ?? models.error) && <div className="alert">{error ?? models.error}</div>}
      {models.data && !models.data.managed && (
        <div className="empty">Aucun serveur de modèles local : l’application utilise un service distant.</div>
      )}
      {models.data?.managed && (
        <>
          <p className="muted">
            Un seul modèle tourne à la fois. « cpu » n’utilise pas la carte graphique ; « gpu » est plus rapide et prend
            de la mémoire vidéo. Un modèle inactif se met en veille et libère sa mémoire.
          </p>
          {models.data.models.map((model) => (
            <section key={model.id} className="card row between">
              <div className="row">
                <strong>{model.id}</strong>
                <span className={STATES[model.state].tone}>{STATES[model.state].label}</span>
              </div>
              {model.state === 'unloaded' ? (
                <button
                  type="button"
                  className="primary"
                  disabled={busy}
                  onClick={() => void act(() => api.loadModel(model.id))}
                >
                  Démarrer
                </button>
              ) : (
                <button type="button" disabled={busy} onClick={() => void act(() => api.unloadModel(model.id))}>
                  Arrêter
                </button>
              )}
            </section>
          ))}
        </>
      )}
    </div>
  );
}
