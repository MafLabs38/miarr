import { useState } from 'react';

/** The profile photo, or the initial when there is none. */
export function Avatar({ src, name }: { src: string; name: string }) {
  const [failed, setFailed] = useState(false);

  if (failed || !src) {
    return (
      <span className="avatar" aria-hidden>
        {name.slice(0, 1).toUpperCase()}
      </span>
    );
  }

  return <img className="avatar" src={src} alt="" loading="lazy" onError={() => setFailed(true)} />;
}
