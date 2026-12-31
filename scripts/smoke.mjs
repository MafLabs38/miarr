// End-to-end check of a running application with a simulated Telegram and model.
const BASE = process.env.MIARR_URL ?? 'http://localhost:8586';
const ADMIN = 555;
let step = '';

async function call(method, path, body, expected = 200) {
  const response = await fetch(BASE + path, {
    method,
    headers: { 'X-Requested-With': 'miarr', ...(body ? { 'Content-Type': 'application/json' } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await response.text();
  check(response.status === expected, `${method} ${path} : attendu ${expected}, reçu ${response.status} ${text}`);
  return text && response.headers.get('content-type')?.includes('json') ? JSON.parse(text) : text;
}

function check(condition, message) {
  if (!condition) throw new Error(`[${step}] ${message}`);
}

function start(name) {
  step = name;
  console.log(`- ${name}`);
}

const stamp = Date.now().toString().slice(-7);

start('statut');
await call('GET', '/health/live');
const status = await call('GET', '/api/status');
check(status.telegramMode === 'Fake', 'lancer avec MIARR__TELEGRAM__MODE=Fake');

start('persona');
const persona = await call('POST', '/api/personas', { name: `Smoke ${stamp}`, systemPrompt: 'Tu es un test.', model: '', temperature: 0.5, maxTokens: 100 }, 201);

start('bot');
const input = { name: 'Bot smoke', phoneNumber: `+3360${stamp}`, apiId: 12345, apiHash: 'a'.repeat(32), personaId: persona.id, commandPrefix: '/', adminIds: [ADMIN], autoConnect: false };
const bot = await call('POST', '/api/bots', input, 201);
check(bot.hasApiHash === true && !('apiHash' in bot), 'apiHash ne doit jamais sortir de l\'API');
check(bot.connection.state === 'Stopped', 'un bot neuf est Stopped');
await call('POST', '/api/bots', input, 409);

start('connexion');
const bots = `/api/bots/${bot.id}`;
check((await call('POST', `${bots}/connect`)).state === 'CodeRequired', 'connect doit demander le code');
const wrong = await call('POST', `${bots}/login`, { value: '00000' });
check(wrong.state === 'CodeRequired' && wrong.error, 'un mauvais code reste en CodeRequired avec une erreur');
check((await call('POST', `${bots}/login`, { value: '12345' })).state === 'Connected', 'le code 12345 connecte');

const sent = () => call('GET', `/api/dev/bots/${bot.id}/sent`);
const incoming = (text, senderId = ADMIN, chatId = 3001) => call('POST', `/api/dev/bots/${bot.id}/incoming`, { chatId, senderId, text }, 204);
const last = async () => (await sent()).at(-1)?.text;

start('envoi');
check((await call('GET', `${bots}/chats`)).some((c) => c.id === 3001), 'chat 3001 attendu');
await call('POST', `${bots}/send`, { chatId: 3001, text: 'bonjour' }, 204);
check((await last()) === 'bonjour', 'le message envoyé doit être enregistré');

start('commandes');
await incoming('/ping');
check((await last()) === 'pong', '/ping doit répondre pong');
const before = (await sent()).length;
await incoming('/ping', 666);
await incoming('/inconnue');
await incoming('bonjour sans commande');
check((await sent()).length === before, 'non admin, commande inconnue et texte libre : silence');
await call('POST', `${bots}/commands`, { name: 'salut', kind: 'text', response: 'Salut !', enabled: true }, 201);
await call('POST', `${bots}/commands`, { name: 'ping', kind: 'text', response: 'x', enabled: true }, 400);
await incoming('/salut');
check((await last()) === 'Salut !', 'commande personnalisée');
await incoming('/ask Ça va ?');
check((await last()) === 'Réponse simulée à : Ça va ?', '/ask passe par le LLM simulé');

start('jobs');
const job = await call('POST', `${bots}/jobs`, { kind: 'persona_reply', chatId: 2001, minMinutes: 1, maxMinutes: 1, minMessageLength: 5, enabled: true }, 201);
await call('POST', `/api/jobs/${job.id}/run`);
check((await last()).startsWith('Réponse simulée à : Salut'), 'le job répond au dernier message de 2001');
await call('POST', `${bots}/sticker`, { chatId: 3001 }, 204);
check((await sent()).at(-1).sticker === true, 'sticker enregistré');

start('essai et simulation');
const reply = await call('POST', `/api/personas/${persona.id}/try`, { message: 'Coucou' });
check(reply.reply === 'Réponse simulée à : Coucou', 'essai de persona');
const simulation = await call('POST', '/api/personas/simulate', { firstPersonaId: persona.id, secondPersonaId: persona.id, opening: 'Parlons burgers', rounds: 2 });
check(simulation.turns.length === 4, '2 tours = 4 répliques');

start('activité et suppression');
check((await call('GET', `/api/activity?botId=${bot.id}`)).length > 0, 'activité attendue');
await call('DELETE', bots, undefined, 204);
await call('GET', bots, undefined, 404);
await call('DELETE', `/api/personas/${persona.id}`, undefined, 204);

console.log('SMOKE OK');
