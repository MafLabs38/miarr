/** Every call to the backend goes through here. Add one function per endpoint below `request`. */
export async function request<T>(method: 'GET' | 'POST' | 'PUT' | 'DELETE', url: string, body?: unknown): Promise<T> {
  const response = await fetch(url, {
    method,
    headers: {
      'X-Requested-With': 'miarr',
      ...(body === undefined ? {} : { 'Content-Type': 'application/json' }),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) throw new Error(await problemMessage(response));
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

async function problemMessage(response: Response): Promise<string> {
  try {
    const problem = (await response.json()) as { title?: string; detail?: string; errors?: Record<string, string[]> };
    const fields = Object.values(problem.errors ?? {}).flat();
    return fields.join(' ') || problem.detail || problem.title || `Erreur ${response.status}`;
  } catch {
    return `Erreur ${response.status}`;
  }
}
