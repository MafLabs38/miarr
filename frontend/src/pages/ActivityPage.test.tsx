import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import type { Activity } from '../api/types';
import { stubFetch } from '../test/fetch';
import { ActivityPage } from './ActivityPage';

const line: Activity = {
  id: 1,
  botId: 1,
  at: '2026-01-02T10:00:00Z',
  kind: 'send',
  chatId: 3001,
  summary: 'Salut',
  success: true,
  error: null,
};

describe('ActivityPage', () => {
  it('shows the lines and marks the failures', async () => {
    const failed: Activity = { ...line, id: 2, kind: 'error', summary: '/ask', success: false, error: 'LLM en panne' };
    stubFetch({ 'GET /api/bots': [], 'GET /api/activity': [failed, line] });

    render(<ActivityPage />);

    expect(await screen.findByText('Salut')).toBeDefined();
    expect(screen.getByText('Échec')).toBeDefined();
    expect(screen.getByText('LLM en panne')).toBeDefined();
  });
});
