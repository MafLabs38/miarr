import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import type { Command } from '../api/types';
import { makeBot } from '../test/data';
import { stubFetch } from '../test/fetch';
import { CommandsTab } from './CommandsTab';

const command: Command = { id: 4, botId: 1, name: 'adresse', kind: 'text', response: 'Rue du Pont', enabled: true };

describe('CommandsTab', () => {
  it('lists the commands and adds one', async () => {
    const mock = stubFetch({ 'GET /api/bots/1/commands': [command], 'POST /api/bots/1/commands': {} });
    render(<CommandsTab bot={makeBot()} />);

    expect(await screen.findByText('/adresse')).toBeDefined();
    await userEvent.type(screen.getByLabelText('Nom'), 'salut');
    await userEvent.type(screen.getByLabelText('Contenu'), 'Bonjour');
    await userEvent.click(screen.getByRole('button', { name: 'Ajouter' }));

    const post = mock.mock.calls.find(([, init]) => init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toEqual({
      name: 'salut',
      kind: 'text',
      response: 'Bonjour',
      enabled: true,
    });
    await vi.waitFor(() => expect(screen.getByLabelText<HTMLInputElement>('Nom').value).toBe(''));
  });

  it('edits then deletes a command', async () => {
    const mock = stubFetch({
      'GET /api/bots/1/commands': [command],
      'PUT /api/commands/4': {},
      'DELETE /api/commands/4': {},
    });
    vi.stubGlobal('confirm', () => true);
    render(<CommandsTab bot={makeBot()} />);

    await userEvent.click(await screen.findByRole('button', { name: 'Modifier' }));
    await userEvent.click(screen.getByRole('button', { name: 'Enregistrer' }));
    await userEvent.click(screen.getByRole('button', { name: 'Supprimer' }));

    const methods = mock.mock.calls.map(([, init]) => init?.method);
    expect(methods).toContain('PUT');
    expect(methods).toContain('DELETE');
  });
});
