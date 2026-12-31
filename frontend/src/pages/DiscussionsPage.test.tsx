import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import { makeBot } from '../test/data';
import { stubFetch } from '../test/fetch';
import { DiscussionsPage } from './DiscussionsPage';

const mia = makeBot({ connection: { state: 'Connected', displayName: 'Mia Wallace', userId: 1001, error: null } });

const message = { outgoing: false, at: '2026-12-29T10:00:00Z', media: 'none', label: null };

const routes = {
  'GET /api/bots': [mia],
  'GET /api/bots/1/chats': [
    { id: 3001, title: 'Le comptoir', kind: 'Group', preview: 'Aperçu du dernier message', lastAt: null, unread: 3 },
  ],
  'GET /api/aquariums': [],
  'GET /api/bots/1/chats/3001/messages?limit=60': [
    { ...message, id: 1, senderId: 42, senderName: 'Paul', text: 'Salut tout le monde' },
    { ...message, id: 2, senderId: 1001, senderName: 'Mia Wallace', text: '', media: 'sticker', label: '😎' },
  ],
  'POST /api/bots/1/send': null,
  'POST /api/bots/1/sticker': null,
  'GET /api/bots/1/sticker-packs': [{ id: '9000000000000000001', title: 'Pulp', count: 1 }],
  'GET /api/bots/1/sticker-packs/9000000000000000001': [{ id: '9000000000000000011', emoji: '🔥' }],
};

describe('DiscussionsPage', () => {
  it('shows the conversation of a chat, with its stickers and the characters', async () => {
    stubFetch(routes);
    render(<DiscussionsPage />);

    await userEvent.click(await screen.findByRole('button', { name: /Le comptoir/ }));

    expect(await screen.findByText('Salut tout le monde')).toBeDefined();
    expect(screen.getByAltText('Sticker 😎').getAttribute('src')).toBe('/api/bots/1/chats/3001/messages/2/media');
    expect(screen.getAllByText('personnage')).toHaveLength(1);
  });

  it('writes in the name of the chosen character', async () => {
    const mock = stubFetch(routes);
    render(<DiscussionsPage />);

    await userEvent.click(await screen.findByRole('button', { name: /Le comptoir/ }));
    await userEvent.type(await screen.findByLabelText('Message'), 'Coucou');
    await userEvent.click(screen.getByRole('button', { name: 'Envoyer' }));

    const post = mock.mock.calls.find(([, init]) => init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toEqual({ chatId: 3001, text: 'Coucou' });
  });

  it('sends the sticker chosen in the library of the account', async () => {
    const mock = stubFetch(routes);
    render(<DiscussionsPage />);

    await userEvent.click(await screen.findByRole('button', { name: /Le comptoir/ }));
    await userEvent.click(await screen.findByRole('button', { name: 'Stickers' }));
    await userEvent.click(await screen.findByRole('button', { name: '🔥' }));

    const post = mock.mock.calls.find(([, init]) => init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toEqual({ chatId: 3001, stickerId: '9000000000000000011' });
  });

  it('asks to connect a character first', async () => {
    stubFetch({ 'GET /api/bots': [makeBot()] });
    render(<DiscussionsPage />);

    expect(await screen.findByText(/Connecte d’abord un personnage/)).toBeDefined();
  });
});
