import { request } from './client';
import type {
  Activity,
  Aquarium,
  AquariumInput,
  Bot,
  BotInput,
  Chat,
  Command,
  CommandInput,
  Connection,
  Group,
  Job,
  JobInput,
  Message,
  Models,
  Persona,
  PersonaInput,
  Sessions,
  SimulationTurn,
  Status,
  Sticker,
  StickerPack,
} from './types';

export const api = {
  status: () => request<Status>('GET', '/api/status'),

  bots: () => request<Bot[]>('GET', '/api/bots'),
  bot: (id: number) => request<Bot>('GET', `/api/bots/${id}`),
  createBot: (input: BotInput) => request<Bot>('POST', '/api/bots', input),
  updateBot: (id: number, input: BotInput) => request<Bot>('PUT', `/api/bots/${id}`, input),
  deleteBot: (id: number) => request<void>('DELETE', `/api/bots/${id}`),

  connect: (id: number) => request<Connection>('POST', `/api/bots/${id}/connect`),
  login: (id: number, value: string) => request<Connection>('POST', `/api/bots/${id}/login`, { value }),
  disconnect: (id: number) => request<Connection>('POST', `/api/bots/${id}/disconnect`),

  sessions: (id: number) => request<Sessions>('GET', `/api/bots/${id}/sessions`),
  checkSessions: (id: number) => request<Sessions>('POST', `/api/bots/${id}/sessions/check`),

  chats: (id: number) => request<Chat[]>('GET', `/api/bots/${id}/chats`),
  send: (id: number, chatId: number, text: string) => request<void>('POST', `/api/bots/${id}/send`, { chatId, text }),
  /** Without a sticker id, one is picked at random. */
  sticker: (id: number, chatId: number, stickerId?: string) =>
    request<void>('POST', `/api/bots/${id}/sticker`, { chatId, stickerId }),
  stickerPacks: (botId: number) => request<StickerPack[]>('GET', `/api/bots/${botId}/sticker-packs`),
  stickers: (botId: number, packId: string) => request<Sticker[]>('GET', `/api/bots/${botId}/sticker-packs/${packId}`),
  stickerImageUrl: (botId: number, stickerId: string) => `/api/bots/${botId}/stickers/${stickerId}/image`,

  messages: (botId: number, chatId: number, limit: number) =>
    request<Message[]>('GET', `/api/bots/${botId}/chats/${chatId}/messages?limit=${limit}`),
  mediaUrl: (botId: number, chatId: number, messageId: number) =>
    `/api/bots/${botId}/chats/${chatId}/messages/${messageId}/media`,
  photoUrl: (botId: number, peerId: number) => `/api/bots/${botId}/peers/${peerId}/photo`,

  jobs: (botId: number) => request<Job[]>('GET', `/api/bots/${botId}/jobs`),
  createJob: (botId: number, input: JobInput) => request<Job>('POST', `/api/bots/${botId}/jobs`, input),
  updateJob: (id: number, input: JobInput) => request<Job>('PUT', `/api/jobs/${id}`, input),
  deleteJob: (id: number) => request<void>('DELETE', `/api/jobs/${id}`),
  runJob: (id: number) => request<Job>('POST', `/api/jobs/${id}/run`),

  commands: (botId: number) => request<Command[]>('GET', `/api/bots/${botId}/commands`),
  createCommand: (botId: number, input: CommandInput) => request<Command>('POST', `/api/bots/${botId}/commands`, input),
  updateCommand: (id: number, input: CommandInput) => request<Command>('PUT', `/api/commands/${id}`, input),
  deleteCommand: (id: number) => request<void>('DELETE', `/api/commands/${id}`),

  personas: () => request<Persona[]>('GET', '/api/personas'),
  createPersona: (input: PersonaInput) => request<Persona>('POST', '/api/personas', input),
  updatePersona: (id: number, input: PersonaInput) => request<Persona>('PUT', `/api/personas/${id}`, input),
  deletePersona: (id: number) => request<void>('DELETE', `/api/personas/${id}`),
  tryPersona: (id: number, message: string) =>
    request<{ reply: string }>('POST', `/api/personas/${id}/try`, { message }),
  simulate: (firstPersonaId: number, secondPersonaId: number, opening: string, rounds: number) =>
    request<{ turns: SimulationTurn[] }>('POST', '/api/personas/simulate', {
      firstPersonaId,
      secondPersonaId,
      opening,
      rounds,
    }),

  aquariums: () => request<Aquarium[]>('GET', '/api/aquariums'),
  createAquarium: (input: AquariumInput) => request<Aquarium>('POST', '/api/aquariums', input),
  updateAquarium: (id: number, input: AquariumInput) => request<Aquarium>('PUT', `/api/aquariums/${id}`, input),
  deleteAquarium: (id: number) => request<void>('DELETE', `/api/aquariums/${id}`),
  playTurn: (id: number) => request<Aquarium>('POST', `/api/aquariums/${id}/turn`),

  playSticker: (id: number) => request<Aquarium>('POST', `/api/aquariums/${id}/sticker`),
  groups: () => request<Group[]>('GET', '/api/groups'),

  models: () => request<Models>('GET', '/api/models'),
  loadModel: (id: string) => request<Models>('POST', `/api/models/${encodeURIComponent(id)}/load`),
  unloadModel: (id: string) => request<Models>('POST', `/api/models/${encodeURIComponent(id)}/unload`),

  activity: (botId?: number) => request<Activity[]>('GET', botId ? `/api/activity?botId=${botId}` : '/api/activity'),
};
