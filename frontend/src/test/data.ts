import type { Bot, Persona } from '../api/types';

export const persona: Persona = {
  id: 3,
  name: 'Mia Wallace',
  systemPrompt: 'Tu es Mia Wallace.',
  model: '',
  temperature: 0.8,
  maxTokens: 300,
};

export function makeBot(over: Partial<Bot> = {}): Bot {
  return {
    id: 1,
    name: 'Mia',
    phoneNumber: '+33600000001',
    apiId: 12,
    hasApiHash: true,
    hasBackupSession: false,
    personaId: null,
    personaName: null,
    commandPrefix: '/',
    adminIds: [],
    autoConnect: false,
    keepBackup: true,
    connection: { state: 'Stopped', displayName: null, userId: null, error: null },
    ...over,
  };
}
