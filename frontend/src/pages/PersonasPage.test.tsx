import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import { persona } from '../test/data';
import { stubFetch } from '../test/fetch';
import { PersonasPage } from './PersonasPage';

describe('PersonasPage', () => {
  it('lists the personas and creates one', async () => {
    const mock = stubFetch({ 'GET /api/personas': [persona], 'POST /api/personas': {} });
    render(<PersonasPage />);
    // The name is also in the lists of the simulation: look for the card.
    expect(await screen.findByRole('button', { name: /Mia Wallace/ })).toBeDefined();

    await userEvent.click(screen.getByRole('button', { name: 'Nouveau persona' }));
    await userEvent.type(screen.getByLabelText('Nom'), 'Butch');
    await userEvent.type(screen.getByLabelText('Prompt système'), 'Tu boxes.');
    await userEvent.click(screen.getByRole('button', { name: 'Enregistrer' }));

    const post = mock.mock.calls.find(([, init]) => init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toEqual({
      name: 'Butch',
      systemPrompt: 'Tu boxes.',
      model: '',
      temperature: 0.8,
      maxTokens: 300,
    });
  });

  it('deletes a persona after confirmation', async () => {
    const mock = stubFetch({ 'GET /api/personas': [persona], 'DELETE /api/personas/3': null });
    vi.stubGlobal('confirm', () => true);
    render(<PersonasPage />);

    await userEvent.click(await screen.findByRole('button', { name: /Mia Wallace/ }));
    await userEvent.click(screen.getByRole('button', { name: 'Supprimer' }));

    expect(mock).toHaveBeenCalledWith('/api/personas/3', expect.objectContaining({ method: 'DELETE' }));
  });

  it('tries a persona', async () => {
    stubFetch({ 'GET /api/personas': [persona], 'POST /api/personas/3/try': { reply: 'Salut toi' } });
    render(<PersonasPage />);

    await userEvent.click(await screen.findByRole('button', { name: /Mia Wallace/ }));
    await userEvent.type(screen.getByLabelText('Message'), 'Coucou');
    await userEvent.click(screen.getByRole('button', { name: 'Essayer' }));

    expect(await screen.findByText('Salut toi')).toBeDefined();
    expect(screen.getByText('Coucou')).toBeDefined();
  });

  it('simulates a conversation', async () => {
    const turns = ['un', 'deux', 'trois', 'quatre'].map((text) => ({ personaName: 'Mia', text }));
    const mock = stubFetch({ 'GET /api/personas': [persona], 'POST /api/personas/simulate': { turns } });
    render(<PersonasPage />);

    await userEvent.type(await screen.findByLabelText('Phrase d’ouverture'), 'Burgers');
    await userEvent.click(screen.getByRole('button', { name: 'Simuler' }));

    expect(await screen.findByText('quatre')).toBeDefined();
    expect(screen.getByText('un')).toBeDefined();
    const post = mock.mock.calls.find(([, init]) => init?.method === 'POST');
    expect(JSON.parse(post?.[1]?.body as string)).toMatchObject({ firstPersonaId: 3, secondPersonaId: 3, rounds: 2 });
  });

  it('shows the error of the language model', async () => {
    const mock = stubFetch({ 'GET /api/personas': [persona] });
    const base = mock.getMockImplementation()!;
    mock.mockImplementation((url, init) =>
      url === '/api/personas/simulate'
        ? Promise.resolve(new Response(JSON.stringify({ detail: 'Service LLM injoignable' }), { status: 502 }))
        : base(url, init),
    );
    render(<PersonasPage />);

    await userEvent.type(await screen.findByLabelText('Phrase d’ouverture'), 'x');
    await userEvent.click(screen.getByRole('button', { name: 'Simuler' }));

    expect(await screen.findByText('Service LLM injoignable')).toBeDefined();
  });
});
