import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import { makeBot } from '../test/data';
import { stubFetch } from '../test/fetch';
import { SessionsPanel } from './SessionsPanel';

const connected = makeBot({ connection: { state: 'Connected', displayName: 'Mia', userId: 42, error: null } });
const sessions = { keepBackup: true, hasBackup: true, checkedAt: '2026-12-30T06:00:00Z', backupCheckedAt: null };

describe('SessionsPanel', () => {
  it('shows both sessions and checks them on demand', async () => {
    const mock = stubFetch({ 'GET /api/bots/1/sessions': sessions, 'POST /api/bots/1/sessions/check': sessions });
    render(<SessionsPanel bot={connected} onChange={() => {}} />);

    expect(await screen.findByText('prête')).toBeDefined();
    await userEvent.click(screen.getByRole('button', { name: 'Vérifier maintenant' }));

    expect(mock).toHaveBeenCalledWith('/api/bots/1/sessions/check', expect.objectContaining({ method: 'POST' }));
  });

  it('saves the backup setting without touching the API hash', async () => {
    const mock = stubFetch({ 'GET /api/bots/1/sessions': sessions, 'PUT /api/bots/1': {} });
    render(<SessionsPanel bot={connected} onChange={() => {}} />);

    await userEvent.click(screen.getByRole('checkbox', { name: 'Garder une session de secours' }));

    const put = mock.mock.calls.find(([, init]) => init?.method === 'PUT');
    expect(JSON.parse(put?.[1]?.body as string)).toMatchObject({ keepBackup: false, apiHash: '' });
  });
});
