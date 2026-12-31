import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import { makeBot } from '../test/data';
import { stubFetch } from '../test/fetch';
import { BotsPage } from './BotsPage';

describe('BotsPage', () => {
  it('lists the bots with their state', async () => {
    const connected = makeBot({
      id: 2,
      name: 'Jules',
      connection: { state: 'Connected', displayName: 'J', userId: 2, error: null },
    });
    stubFetch({ 'GET /api/bots': [makeBot(), connected], 'GET /api/personas': [] });

    render(<BotsPage />);

    expect(await screen.findByText('Jules')).toBeDefined();
    expect(screen.getByText('Arrêté')).toBeDefined();
    expect(screen.getByText('Connecté')).toBeDefined();
  });

  it('says when there is no bot', async () => {
    stubFetch({ 'GET /api/bots': [], 'GET /api/personas': [] });

    render(<BotsPage />);

    expect(await screen.findByText('Aucun bot pour le moment.')).toBeDefined();
  });

  it('creates a bot', async () => {
    const mock = stubFetch({ 'GET /api/bots': [], 'GET /api/personas': [], 'POST /api/bots': {} });
    const user = userEvent.setup();
    render(<BotsPage />);

    await user.click(screen.getByRole('button', { name: 'Ajouter un bot' }));
    await user.type(screen.getByLabelText('Nom'), 'Mia');
    await user.type(screen.getByLabelText('Téléphone'), '+33 6 00 00 00 01');
    await user.type(screen.getByLabelText('API ID'), '12');
    await user.type(screen.getByLabelText('API hash'), 'abc');
    await user.type(screen.getByLabelText('Administrateurs'), '555, 777');
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    await vi.waitFor(() => expect(screen.queryByRole('button', { name: 'Enregistrer' })).toBeNull());
    const post = mock.mock.calls.find(([url, init]) => url === '/api/bots' && init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toMatchObject({
      phoneNumber: '+33600000001',
      apiId: 12,
      adminIds: [555, 777],
      personaId: null,
      commandPrefix: '/',
    });
  });

  it('refuses an administrator that is not a number', async () => {
    const mock = stubFetch({ 'GET /api/bots': [], 'GET /api/personas': [] });
    const user = userEvent.setup();
    render(<BotsPage />);

    await user.click(screen.getByRole('button', { name: 'Ajouter un bot' }));
    await user.type(screen.getByLabelText('Administrateurs'), 'bob');
    await user.click(screen.getByRole('button', { name: 'Enregistrer' }));

    expect(await screen.findByText(/identifiants numériques/)).toBeDefined();
    expect(mock.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(false);
  });
});
