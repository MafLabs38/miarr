import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import { makeBot } from '../test/data';
import { stubFetch } from '../test/fetch';
import { ChatsTab } from './ChatsTab';

const connected = makeBot({ connection: { state: 'Connected', displayName: 'Mia', userId: 1, error: null } });

const chats = [
  { id: 2001, title: 'Alice', kind: 'User' },
  { id: 3001, title: 'Groupe de test', kind: 'Group' },
];

describe('ChatsTab', () => {
  it('filters the chats and sends a message', async () => {
    const mock = stubFetch({ 'GET /api/bots/1/chats': chats, 'POST /api/bots/1/send': null });
    render(<ChatsTab bot={connected} />);
    await screen.findByText('Alice');

    await userEvent.type(screen.getByLabelText('Rechercher'), 'GROUPE');
    expect(screen.queryByText('Alice')).toBeNull();
    await userEvent.click(screen.getByRole('button', { name: 'Groupe de test' }));
    await userEvent.type(screen.getByLabelText('Message'), 'Salut');
    await userEvent.click(screen.getByRole('button', { name: 'Envoyer' }));

    expect(await screen.findByText('Message envoyé.')).toBeDefined();
    const post = mock.mock.calls.find(([url]) => url === '/api/bots/1/send');
    expect(JSON.parse(post?.[1]?.body as string)).toEqual({ chatId: 3001, text: 'Salut' });
  });

  it('asks to connect a stopped bot without calling Telegram', () => {
    const mock = stubFetch({});
    vi.stubGlobal('fetch', mock);

    render(<ChatsTab bot={makeBot()} />);

    expect(screen.getByText('Connecte le bot pour voir ses conversations.')).toBeDefined();
    expect(mock).not.toHaveBeenCalled();
  });
});
