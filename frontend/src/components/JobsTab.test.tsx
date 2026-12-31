import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import type { Job } from '../api/types';
import { makeBot } from '../test/data';
import { stubFetch } from '../test/fetch';
import { JobsTab } from './JobsTab';

const job: Job = {
  id: 7,
  botId: 1,
  kind: 'persona_reply',
  chatId: 2001,
  minMinutes: 30,
  maxMinutes: 60,
  minMessageLength: 10,
  enabled: true,
  nextRunAt: null,
  lastRunAt: null,
  lastError: null,
};

const connected = makeBot({ connection: { state: 'Connected', displayName: 'Mia', userId: 1, error: null } });

describe('JobsTab', () => {
  it('lists the jobs and runs one', async () => {
    const mock = stubFetch({ 'GET /api/bots/1/jobs': [job], 'POST /api/jobs/7/run': job });
    render(<JobsTab bot={makeBot()} />);

    expect(await screen.findByText('toutes les 30–60 min')).toBeDefined();
    await userEvent.click(screen.getByRole('button', { name: 'Lancer maintenant' }));

    expect(mock).toHaveBeenCalledWith('/api/jobs/7/run', expect.objectContaining({ method: 'POST' }));
  });

  it('shows the error of the server', async () => {
    const mock = stubFetch({ 'GET /api/bots/1/jobs': [job] });
    const base = mock.getMockImplementation()!;
    mock.mockImplementation((url, init) =>
      url === '/api/jobs/7/run'
        ? Promise.resolve(new Response(JSON.stringify({ detail: 'Bot non connecté' }), { status: 409 }))
        : base(url, init),
    );
    render(<JobsTab bot={makeBot()} />);

    await userEvent.click(await screen.findByRole('button', { name: 'Lancer maintenant' }));

    expect(await screen.findByText('Bot non connecté')).toBeDefined();
  });

  it('adds a job for a chat of a connected bot', async () => {
    const mock = stubFetch({
      'GET /api/bots/1/jobs': [],
      'GET /api/bots/1/chats': [{ id: 3001, title: 'Groupe', kind: 'Group' }],
      'POST /api/bots/1/jobs': {},
    });
    render(<JobsTab bot={connected} />);

    await screen.findByRole('option', { name: 'Groupe' });
    await userEvent.selectOptions(screen.getByLabelText('Conversation'), '3001');
    await userEvent.click(screen.getByRole('button', { name: 'Ajouter' }));

    const post = mock.mock.calls.find(([, init]) => init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toMatchObject({ chatId: 3001, minMinutes: 30, maxMinutes: 60 });
  });
});
