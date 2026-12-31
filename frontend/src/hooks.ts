import { useCallback, useEffect, useRef, useState, useSyncExternalStore } from 'react';

/** Loads data, reloads on demand, and every `everyMs` when given. `load` may change between renders. */
export function useLoad<T>(load: () => Promise<T>, key: string, everyMs?: number) {
  const [data, setData] = useState<T>();
  const [error, setError] = useState<string>();
  const loader = useRef(load);
  useEffect(() => {
    loader.current = load;
  });

  const reload = useCallback(async () => {
    try {
      setData(await loader.current());
      setError(undefined);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : String(cause));
    }
  }, []);

  useEffect(() => {
    void reload();
    if (!everyMs) return;
    const timer = setInterval(() => void reload(), everyMs);
    return () => clearInterval(timer);
  }, [reload, key, everyMs]);

  return { data, error, reload };
}

function subscribe(onChange: () => void) {
  window.addEventListener('hashchange', onChange);
  return () => window.removeEventListener('hashchange', onChange);
}

/** "#/bots/3" gives ["bots", "3"]. Navigate with <a href="#/bots/3">. */
export function useHashRoute(): string[] {
  const hash = useSyncExternalStore(subscribe, () => window.location.hash);
  return hash.replace(/^#\/?/, '').split('/').filter(Boolean);
}
