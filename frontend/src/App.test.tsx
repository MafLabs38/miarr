import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { App } from './App';
import { stubFetch } from './test/fetch';

describe('App', () => {
  it('says when Telegram is simulated', async () => {
    stubFetch({
      'GET /api/status': { version: '0.0.0', telegramMode: 'Fake', llmConfigured: false, name: 'Miarr', logoUrl: null },
    });

    render(<App />);

    expect(await screen.findByText('Mode simulé')).toBeDefined();
  });

  it('shows which lab the instance belongs to at the bottom of the menu', async () => {
    stubFetch({
      'GET /api/status': {
        version: '1.2.3',
        telegramMode: 'Real',
        llmConfigured: true,
        name: 'My lab',
        logoUrl: '/api/identity/logo',
      },
    });

    render(<App />);

    expect((await screen.findByAltText('My lab')).getAttribute('src')).toBe('/api/identity/logo');
    expect(screen.getByText('v1.2.3')).toBeDefined();
  });
});
