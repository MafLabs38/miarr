import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';

import { stubFetch } from '../test/fetch';
import { ModelPage } from './ModelPage';

describe('ModelPage', () => {
  it('starts and stops the models', async () => {
    const mock = stubFetch({
      'GET /api/models': {
        managed: true,
        models: [
          { id: 'a-cpu', state: 'unloaded' },
          { id: 'b-cpu', state: 'loaded' },
        ],
      },
      'POST /api/models/a-cpu/load': {},
      'POST /api/models/b-cpu/unload': {},
    });
    render(<ModelPage />);

    await userEvent.click(await screen.findByRole('button', { name: 'Démarrer' }));
    await userEvent.click(screen.getByRole('button', { name: 'Arrêter' }));

    expect(mock).toHaveBeenCalledWith('/api/models/a-cpu/load', expect.objectContaining({ method: 'POST' }));
    expect(mock).toHaveBeenCalledWith('/api/models/b-cpu/unload', expect.objectContaining({ method: 'POST' }));
  });

  it('says when there is no local server', async () => {
    stubFetch({ 'GET /api/models': { managed: false, models: [] } });
    render(<ModelPage />);

    expect(await screen.findByText(/service distant/)).toBeDefined();
  });
});
