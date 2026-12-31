// Mirror of src/Miarr/Api/Dtos.cs: change both or neither.
export type ConnectionState = 'Stopped' | 'Connecting' | 'CodeRequired' | 'PasswordRequired' | 'Connected' | 'Error';

export interface Connection {
  state: ConnectionState;
  displayName: string | null;
  userId: number | null;
  error: string | null;
}

export interface BotInput {
  name: string;
  phoneNumber: string;
  apiId: number;
  /** Empty on edit: keep the stored one. */
  apiHash: string;
  personaId: number | null;
  commandPrefix: string;
  adminIds: number[];
  autoConnect: boolean;
  keepBackup: boolean;
}

export interface Bot extends Omit<BotInput, 'apiHash'> {
  id: number;
  hasApiHash: boolean;
  hasBackupSession: boolean;
  personaName: string | null;
  connection: Connection;
}

export interface Chat {
  id: number;
  title: string;
  kind: 'User' | 'Group' | 'Channel';
  preview: string | null;
  lastAt: string | null;
  unread: number;
}

export interface Sessions {
  keepBackup: boolean;
  hasBackup: boolean;
  checkedAt: string | null;
  backupCheckedAt: string | null;
}

/** Sticker ids are strings: they do not fit in a number. */
export interface StickerPack {
  id: string;
  title: string;
  count: number;
}

export interface Sticker {
  id: string;
  emoji: string;
}

export type MediaKind = 'none' | 'photo' | 'sticker' | 'videosticker' | 'other';

export interface Message {
  id: number;
  senderId: number;
  senderName: string;
  text: string;
  outgoing: boolean;
  at: string;
  media: MediaKind;
  /** The emoji of a sticker, or what an unshown media is. */
  label: string | null;
}

export interface PersonaInput {
  name: string;
  systemPrompt: string;
  model: string;
  temperature: number;
  maxTokens: number;
}

export interface Persona extends PersonaInput {
  id: number;
}

export interface SimulationTurn {
  personaName: string;
  text: string;
}

export type JobKind = 'persona_reply' | 'sticker';

export interface JobInput {
  kind: JobKind;
  chatId: number;
  minMinutes: number;
  maxMinutes: number;
  minMessageLength: number;
  enabled: boolean;
}

export interface Job extends JobInput {
  id: number;
  botId: number;
  nextRunAt: string | null;
  lastRunAt: string | null;
  lastError: string | null;
}

export type CommandKind = 'text' | 'persona';

export interface CommandInput {
  name: string;
  kind: CommandKind;
  response: string;
  enabled: boolean;
}

export interface Command extends CommandInput {
  id: number;
  botId: number;
}

export type Language = 'fr' | 'en' | 'auto';

export interface AquariumInput {
  name: string;
  chatId: number;
  botIds: number[];
  language: Language;
  scene: string;
  minSeconds: number;
  maxSeconds: number;
  history: number;
  maxInRow: number;
  listenHumans: boolean;
  enabled: boolean;
  stickers: boolean;
  stickerMinMinutes: number;
  stickerMaxMinutes: number;
}

export interface Aquarium extends AquariumInput {
  id: number;
  nextTurnAt: string | null;
  note: string | null;
  error: string | null;
  stickerError: string | null;
}

export interface Group {
  id: number;
  title: string;
  kind: 'Group' | 'Channel';
  /** The connected bots that are in it. */
  botIds: number[];
}

export type ModelState = 'loaded' | 'loading' | 'sleeping' | 'unloaded';

export interface Models {
  managed: boolean;
  models: { id: string; state: ModelState }[];
}

export interface Activity {
  id: number;
  botId: number;
  at: string;
  kind: string;
  chatId: number | null;
  summary: string;
  success: boolean;
  error: string | null;
}

export interface Status {
  name: string;
  logoUrl: string | null;
  version: string;
  telegramMode: 'Real' | 'Fake';
  llmConfigured: boolean;
}
