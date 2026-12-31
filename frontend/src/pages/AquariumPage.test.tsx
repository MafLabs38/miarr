import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import type { Aquarium } from '../api/types';
import { makeBot } from '../test/data';
import { stubFetch } from '../test/fetch';
import { AquariumPage } from './AquariumPage';

const connected = makeBot({
  personaName: 'Mia Wallace',
  connection: { state: 'Connected', displayName: 'Mia', userId: 1001, error: null },
});

const aquarium: Aquarium = {
  id: 4,
  name: 'Bocal',
  chatId: 3001,
  botIds: [1],
  language: 'fr',
  scene: '',
  minSeconds: 20,
  maxSeconds: 90,
  history: 12,
  maxInRow: 20,
  listenHumans: true,
  enabled: false,
  stickers: false,
  stickerMinMinutes: 10,
  stickerMaxMinutes: 30,
  stickerError: null,
  nextTurnAt: null,
  note: null,
  error: null,
};

describe('AquariumPage', () => {
  it('creates an aquarium in the chosen group, with its stickers', async () => {
    const mock = stubFetch({
      'GET /api/aquariums': [],
      'GET /api/bots': [connected],
      'GET /api/groups': [
        { id: 4001, title: 'Mon canal', kind: 'Channel', botIds: [1] },
        { id: 3001, title: 'Groupe de test', kind: 'Group', botIds: [1] },
      ],
      'POST /api/aquariums': {},
    });
    render(<AquariumPage />);

    // A channel is shown but cannot be chosen.
    expect(await screen.findByText('Mon canal')).toBeDefined();
    expect(screen.queryByRole('option', { name: 'Mon canal' })).toBeNull();
    await userEvent.click(screen.getByRole('button', { name: 'Faire discuter ici' }));
    await userEvent.type(screen.getByLabelText('Nom'), 'Bocal');
    await userEvent.clear(screen.getByLabelText('Intervalle minimum (minutes)'));
    await userEvent.type(screen.getByLabelText('Intervalle minimum (minutes)'), '5');
    await userEvent.selectOptions(screen.getByLabelText('Langue'), 'en');
    await userEvent.click(screen.getByRole('button', { name: 'Créer' }));

    const post = mock.mock.calls.find(([, init]) => init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toMatchObject({
      name: 'Bocal',
      botIds: [1],
      chatId: 3001,
      language: 'en',
      enabled: false,
      stickers: true,
      stickerMinMinutes: 5,
      stickerMaxMinutes: 30,
    });
  });

  it('starts an aquarium and shows why nothing is said', async () => {
    const mock = stubFetch({
      'GET /api/aquariums': [{ ...aquarium, note: 'Les bots attendent qu’un humain parle' }],
      'GET /api/bots': [connected],
      'GET /api/groups': [],
      'PUT /api/aquariums/4': {},
    });
    render(<AquariumPage />);

    expect(await screen.findByText('Les bots attendent qu’un humain parle')).toBeDefined();
    await userEvent.click(screen.getByRole('button', { name: 'Démarrer' }));

    const put = mock.mock.calls.find(([, init]) => init?.method === 'PUT');
    expect(JSON.parse(put?.[1]?.body as string)).toMatchObject({ enabled: true, botIds: [1] });
  });
});
