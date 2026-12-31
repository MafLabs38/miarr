import { useState, type FormEvent } from 'react';

import { api } from '../api/endpoints';
import type { Aquarium, AquariumInput, Bot, Group, Language } from '../api/types';
import { errorMessage } from '../errors';
import { useLoad } from '../hooks';
import { PageTitle } from '../components/PageTitle';

const LANGUAGES: Record<Language, string> = { fr: 'Français', en: 'Anglais', auto: 'Celle du dernier message' };

export function AquariumPage() {
  const aquariums = useLoad(() => api.aquariums(), 'aquariums', 3000);
  const bots = useLoad(() => api.bots(), 'aquarium-bots', 5000);
  const connectedIds = bots.data?.filter((bot) => bot.connection.state === 'Connected').map((bot) => bot.id) ?? [];
  // Loaded once per set of connected bots, not polled: Telegram limits how often the chats can be listed.
  const groups = useLoad(() => api.groups(), `groups-${connectedIds.join('-')}`);
  const [editing, setEditing] = useState<Aquarium>();
  const [preset, setPreset] = useState<Group>();
  const [formVersion, setFormVersion] = useState(0);
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState<number>();

  async function act(id: number, action: () => Promise<unknown>) {
    setError(undefined);
    setBusy(id);
    try {
      await action();
    } catch (cause) {
      setError(errorMessage(cause));
    }
    await aquariums.reload();
    setBusy(undefined);
  }

  async function save(input: AquariumInput) {
    if (editing) await api.updateAquarium(editing.id, input);
    else await api.createAquarium(input);
    close();
    await aquariums.reload();
  }

  // A new key gives an empty form.
  function close() {
    setEditing(undefined);
    setPreset(undefined);
    setFormVersion((version) => version + 1);
  }

  function talkIn(group: Group) {
    setEditing(undefined);
    setPreset(group);
    setFormVersion((version) => version + 1);
  }

  function remove(aquarium: Aquarium) {
    if (!window.confirm(`Supprimer l’aquarium « ${aquarium.name} » ?`)) return;
    if (editing?.id === aquarium.id) close();
    void act(aquarium.id, () => api.deleteAquarium(aquarium.id));
  }

  const names = (botIds: number[]) =>
    botIds
      .map((id) => bots.data?.find((bot) => bot.id === id))
      .map((bot) => bot?.personaName ?? bot?.name ?? '?')
      .join(', ');

  return (
    <div className="stack">
      <div className="page-header">
        <PageTitle scope="Intelligence" title="Aquarium" />
      </div>
      <p className="muted">Plusieurs bots discutent dans un même groupe, chacun avec son persona.</p>
      {(error ?? aquariums.error) && <div className="alert">{error ?? aquariums.error}</div>}
      {aquariums.data?.length === 0 && <div className="empty">Aucun aquarium.</div>}
      {aquariums.data?.map((aquarium) => (
        <section key={aquarium.id} className="card stack">
          <div className="row between">
            <h2>{aquarium.name}</h2>
            <span className={aquarium.enabled ? 'badge ok' : 'badge'}>{aquarium.enabled ? 'En marche' : 'Arrêté'}</span>
          </div>
          <div className="muted">
            {names(aquarium.botIds)} · {LANGUAGES[aquarium.language]} · un message toutes les {aquarium.minSeconds}–
            {aquarium.maxSeconds} s
          </div>
          {aquarium.note && <div className="muted">{aquarium.note}</div>}
          {aquarium.error && <div className="alert">{aquarium.error}</div>}
          {aquarium.stickerError && <div className="alert">Stickers : {aquarium.stickerError}</div>}
          <div className="muted">
            {aquarium.stickers
              ? `Un sticker toutes les ${aquarium.stickerMinMinutes}–${aquarium.stickerMaxMinutes} min`
              : 'Sans stickers'}
          </div>
          <div className="row">
            <button
              type="button"
              className={aquarium.enabled ? undefined : 'primary'}
              onClick={() =>
                void act(aquarium.id, () => api.updateAquarium(aquarium.id, toInput(aquarium, !aquarium.enabled)))
              }
            >
              {aquarium.enabled ? 'Arrêter' : 'Démarrer'}
            </button>
            <button
              type="button"
              disabled={busy === aquarium.id}
              onClick={() => void act(aquarium.id, () => api.playTurn(aquarium.id))}
            >
              Faire parler maintenant
            </button>
            <button
              type="button"
              disabled={busy === aquarium.id}
              onClick={() => void act(aquarium.id, () => api.playSticker(aquarium.id))}
            >
              Envoyer un sticker
            </button>
            <button type="button" onClick={() => setEditing(aquarium)}>
              Modifier
            </button>
            <button type="button" className="danger" onClick={() => remove(aquarium)}>
              Supprimer
            </button>
          </div>
        </section>
      ))}
      <section className="card stack">
        <div className="row between">
          <h2>Groupes et canaux de tes bots</h2>
          <button type="button" onClick={() => void groups.reload()}>
            Actualiser
          </button>
        </div>
        {groups.error && <div className="alert">{groups.error}</div>}
        {groups.data?.length === 0 && <span className="muted">Connecte un bot pour voir ses groupes.</span>}
        {groups.data?.map((group) => (
          <div key={group.id} className="row between">
            <div className="row">
              <strong>{group.title}</strong>
              <span className="badge">{group.kind === 'Group' ? 'Groupe' : 'Canal'}</span>
              <span className="muted">{names(group.botIds)}</span>
            </div>
            {group.kind === 'Group' ? (
              <button type="button" onClick={() => talkIn(group)}>
                Faire discuter ici
              </button>
            ) : (
              <span className="muted">Diffusion seule : les bots ne peuvent pas y discuter</span>
            )}
          </div>
        ))}
      </section>
      {bots.data && (
        <AquariumForm
          key={editing?.id ?? `new-${formVersion}`}
          initial={editing}
          preset={preset}
          groups={groups.data?.filter((group) => group.kind === 'Group') ?? []}
          bots={bots.data}
          onSubmit={save}
          onCancel={close}
        />
      )}
    </div>
  );
}

function toInput(aquarium: Aquarium, enabled: boolean): AquariumInput {
  const { name, chatId, botIds, language, scene, minSeconds, maxSeconds, history, maxInRow, listenHumans } = aquarium;
  const { stickers, stickerMinMinutes, stickerMaxMinutes } = aquarium;
  return {
    name,
    chatId,
    botIds,
    language,
    scene,
    minSeconds,
    maxSeconds,
    history,
    maxInRow,
    listenHumans,
    enabled,
    stickers,
    stickerMinMinutes,
    stickerMaxMinutes,
  };
}

interface FormProps {
  initial?: Aquarium;
  /** The group chosen in the list: the form starts with it and its bots. */
  preset?: Group;
  groups: Group[];
  bots: Bot[];
  onSubmit(input: AquariumInput): Promise<void>;
  onCancel(): void;
}

function AquariumForm({ initial, preset, groups, bots, onSubmit, onCancel }: FormProps) {
  const [name, setName] = useState(initial?.name ?? '');
  const [botIds, setBotIds] = useState(initial?.botIds ?? preset?.botIds ?? []);
  const chosen = initial?.chatId ?? preset?.id;
  const [chatId, setChatId] = useState(chosen ? String(chosen) : '');
  const [language, setLanguage] = useState<Language>(initial?.language ?? 'fr');
  const [scene, setScene] = useState(initial?.scene ?? '');
  const [minSeconds, setMinSeconds] = useState(String(initial?.minSeconds ?? 20));
  const [maxSeconds, setMaxSeconds] = useState(String(initial?.maxSeconds ?? 90));
  const [history, setHistory] = useState(String(initial?.history ?? 12));
  const [maxInRow, setMaxInRow] = useState(String(initial?.maxInRow ?? 20));
  const [listenHumans, setListenHumans] = useState(initial?.listenHumans ?? true);
  const [stickers, setStickers] = useState(initial?.stickers ?? true);
  const [stickerMin, setStickerMin] = useState(String(initial?.stickerMinMinutes ?? 10));
  const [stickerMax, setStickerMax] = useState(String(initial?.stickerMaxMinutes ?? 30));
  const [error, setError] = useState<string>();
  const group = groups.find((candidate) => String(candidate.id) === chatId);

  function toggle(id: number) {
    setBotIds((ids) => (ids.includes(id) ? ids.filter((other) => other !== id) : [...ids, id]));
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    setError(undefined);
    try {
      await onSubmit({
        name,
        chatId: Number(chatId),
        botIds,
        language,
        scene,
        minSeconds: Number(minSeconds),
        maxSeconds: Number(maxSeconds),
        history: Number(history),
        maxInRow: Number(maxInRow),
        listenHumans,
        enabled: initial?.enabled ?? false,
        stickers,
        stickerMinMinutes: Number(stickerMin),
        stickerMaxMinutes: Number(stickerMax),
      });
    } catch (cause) {
      setError(errorMessage(cause));
    }
  }

  return (
    <form className="card stack" onSubmit={(event) => void submit(event)}>
      <h2>{initial ? 'Modifier l’aquarium' : 'Nouvel aquarium'}</h2>
      <label>
        Nom
        <input value={name} onChange={(e) => setName(e.target.value)} />
      </label>
      <fieldset className="stack">
        <legend>Participants</legend>
        {bots.length === 0 && <span className="muted">Crée d’abord des bots.</span>}
        {bots.map((bot) => (
          <label key={bot.id} className="check">
            <input type="checkbox" checked={botIds.includes(bot.id)} onChange={() => toggle(bot.id)} />
            {bot.name} — {bot.personaName ?? 'sans persona'}
            {bot.connection.state !== 'Connected' && ' (non connecté)'}
            {group && bot.connection.state === 'Connected' && !group.botIds.includes(bot.id) && ' (pas dans ce groupe)'}
          </label>
        ))}
      </fieldset>
      <label>
        Groupe
        {groups.length > 0 ? (
          <select value={chatId} onChange={(e) => setChatId(e.target.value)}>
            <option value="">choisir…</option>
            {groups.map((candidate) => (
              <option key={candidate.id} value={candidate.id}>
                {candidate.title}
              </option>
            ))}
          </select>
        ) : (
          <input
            type="number"
            value={chatId}
            placeholder="connecte un bot pour voir ses groupes"
            onChange={(e) => setChatId(e.target.value)}
          />
        )}
      </label>
      <label>
        Langue
        <select value={language} onChange={(e) => setLanguage(e.target.value as Language)}>
          {Object.entries(LANGUAGES).map(([value, label]) => (
            <option key={value} value={value}>
              {label}
            </option>
          ))}
        </select>
      </label>
      <label>
        Situation (facultatif)
        <textarea
          value={scene}
          placeholder="Une fin de soirée au bar, tout le monde se chambre."
          onChange={(e) => setScene(e.target.value)}
        />
      </label>
      <label>
        Délai minimum entre deux messages (secondes)
        <input type="number" min={5} value={minSeconds} onChange={(e) => setMinSeconds(e.target.value)} />
      </label>
      <label>
        Délai maximum (secondes)
        <input type="number" min={5} value={maxSeconds} onChange={(e) => setMaxSeconds(e.target.value)} />
      </label>
      <label>
        Messages récents lus avant de répondre
        <input type="number" min={1} max={40} value={history} onChange={(e) => setHistory(e.target.value)} />
      </label>
      <label>
        Messages de bots d’affilée avant d’attendre un humain (0 : sans limite)
        <input type="number" min={0} value={maxInRow} onChange={(e) => setMaxInRow(e.target.value)} />
      </label>
      <label className="check">
        <input type="checkbox" checked={listenHumans} onChange={(e) => setListenHumans(e.target.checked)} />
        Répondre aussi aux autres membres du groupe
      </label>
      <fieldset className="stack">
        <legend>Stickers</legend>
        <label className="check">
          <input type="checkbox" checked={stickers} onChange={(e) => setStickers(e.target.checked)} />
          Envoyer des stickers au hasard, tirés des packs de chaque compte
        </label>
        {stickers && (
          <>
            <label>
              Intervalle minimum (minutes)
              <input type="number" min={1} value={stickerMin} onChange={(e) => setStickerMin(e.target.value)} />
            </label>
            <label>
              Intervalle maximum (minutes)
              <input type="number" min={1} value={stickerMax} onChange={(e) => setStickerMax(e.target.value)} />
            </label>
          </>
        )}
      </fieldset>
      {error && <div className="alert">{error}</div>}
      <div className="row">
        <button type="submit" className="primary">
          {initial ? 'Enregistrer' : 'Créer'}
        </button>
        {initial && (
          <button type="button" onClick={onCancel}>
            Annuler
          </button>
        )}
      </div>
    </form>
  );
}
