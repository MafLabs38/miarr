import { useState } from 'react';

import { api } from '../api/endpoints';
import { useLoad } from '../hooks';

interface Props {
  botId: number;
  onPick(stickerId: string): void;
}

/** The stickers of the account: recent ones, favourites, then its packs. */
export function StickerPicker({ botId, onPick }: Props) {
  const packs = useLoad(() => api.stickerPacks(botId), `packs-${botId}`);
  const [packId, setPackId] = useState<string>();
  const current = packs.data?.find((pack) => pack.id === packId) ?? packs.data?.[0];

  return (
    <div className="sticker-picker">
      {packs.error && <div className="alert">{packs.error}</div>}
      {!packs.data && !packs.error && <span className="muted">Chargement des stickers…</span>}
      {packs.data?.length === 0 && <span className="muted">Ce compte n’a aucun sticker.</span>}
      <div className="pack-tabs">
        {packs.data?.map((pack) => (
          <button
            key={pack.id}
            type="button"
            className={pack.id === current?.id ? 'active' : ''}
            aria-pressed={pack.id === current?.id}
            onClick={() => setPackId(pack.id)}
          >
            {pack.title}
          </button>
        ))}
      </div>
      {current && <Pack key={current.id} botId={botId} packId={current.id} onPick={onPick} />}
    </div>
  );
}

function Pack({ botId, packId, onPick }: Props & { packId: string }) {
  const stickers = useLoad(() => api.stickers(botId, packId), `stickers-${botId}-${packId}`);

  return (
    <>
      {stickers.error && <div className="alert">{stickers.error}</div>}
      <div className="sticker-grid">
        {stickers.data?.map((sticker) => (
          <button key={sticker.id} type="button" onClick={() => onPick(sticker.id)}>
            <img src={api.stickerImageUrl(botId, sticker.id)} alt={sticker.emoji} loading="lazy" />
          </button>
        ))}
      </div>
    </>
  );
}
