import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import type { Connection, ConnectionState } from '../api/types';
import { stubFetch } from '../test/fetch';
import { ConnectionPanel } from './ConnectionPanel';

function connection(state: ConnectionState, over: Partial<Connection> = {}): Connection {
  return { state, displayName: null, userId: null, error: null, ...over };
}

describe('ConnectionPanel', () => {
  it('offers to connect a stopped bot', async () => {
    const mock = stubFetch({ 'POST /api/bots/1/connect': {} });
    const onChange = vi.fn();
    render(<ConnectionPanel botId={1} connection={connection('Stopped')} onChange={onChange} />);

    await userEvent.click(screen.getByRole('button', { name: 'Connecter' }));

    expect(mock).toHaveBeenCalledWith('/api/bots/1/connect', expect.objectContaining({ method: 'POST' }));
    expect(onChange).toHaveBeenCalled();
  });

  it('sends the code then forgets it', async () => {
    const mock = stubFetch({ 'POST /api/bots/1/login': {} });
    render(<ConnectionPanel botId={1} connection={connection('CodeRequired')} onChange={() => {}} />);

    await userEvent.type(screen.getByLabelText('Code reçu sur Telegram'), '12345');
    await userEvent.click(screen.getByRole('button', { name: 'Valider' }));

    expect(mock.mock.calls[0]?.[1]?.body).toBe('{"value":"12345"}');
    expect(screen.getByLabelText<HTMLInputElement>('Code reçu sur Telegram').value).toBe('');
  });

  it('asks for the password in a hidden field', () => {
    render(<ConnectionPanel botId={1} connection={connection('PasswordRequired')} onChange={() => {}} />);

    expect(screen.getByLabelText<HTMLInputElement>('Mot de passe à deux facteurs').type).toBe('password');
  });

  it('shows who is connected', () => {
    const connected = connection('Connected', { displayName: 'Mia', userId: 42 });
    render(<ConnectionPanel botId={1} connection={connected} onChange={() => {}} />);

    expect(screen.getByText('Connecté en tant que Mia (id 42)')).toBeDefined();
    expect(screen.getByRole('button', { name: 'Déconnecter' })).toBeDefined();
  });

  it('shows the errors of the server', async () => {
    stubFetch({});
    render(
      <ConnectionPanel botId={1} connection={connection('Error', { error: 'API hash refusé' })} onChange={() => {}} />,
    );

    await userEvent.click(screen.getByRole('button', { name: 'Connecter' }));

    expect(screen.getByText('API hash refusé')).toBeDefined();
    expect(await screen.findByText(/Non prévu/)).toBeDefined();
  });
});
