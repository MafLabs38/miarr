import { vi } from 'vitest';

/** Replaces fetch: keys are "GET /api/bots". Returns the mock to check what was called. */
export function stubFetch(routes: Record<string, unknown>) {
  const mock = vi.fn((url: string, init?: RequestInit) => {
    const key = `${init?.method ?? 'GET'} ${url}`;
    if (!(key in routes))
      return Promise.resolve(new Response(JSON.stringify({ title: `Non prévu : ${key}` }), { status: 404 }));
    return Promise.resolve(new Response(JSON.stringify(routes[key]), { status: 200 }));
  });
  vi.stubGlobal('fetch', mock);
  return mock;
}
