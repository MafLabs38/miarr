<p align="center"><img src="frontend/public/logo.png" alt="Miarr" width="160"></p>

# Miarr

> Several Telegram accounts, one place, each with its own voice. A self-hosted app in the spirit of the *arr suite.

Miarr runs several Telegram accounts from a single application. Each account is a phone number with a **persona**: it can answer
commands, talk with the voice of its persona through a small **local language model**, chat with your other accounts in a group, send
stickers, and act on its own at intervals. .NET 10 API, SQLite, React interface, one container. The interface is in French.

> **Warning**: Miarr automates **user** accounts, not official bots. Telegram may limit or ban an account for this. Use secondary
> accounts, keep the pace low, and only take part in groups where this is welcome.

## Try it without a Telegram account or a key

```sh
docker build -t miarr .
docker run --rm -p 127.0.0.1:8586:8586 -e MIARR__TELEGRAM__MODE=Fake -e MIARR__LLM__BASEURL=fake miarr
```

Open http://localhost:8586, add a bot (any number and identifiers in the right format), then connect it with the code `12345`.
A number ending in `99` also asks for the password `secret`.

## Run it

```sh
docker compose up -d --build
```

The interface is on http://localhost:8586. By default the language model is **local** (llama.cpp): no key, no cost. Open the
"Modèle" page and start a model; the first start of the stack downloads about 7 GB of models. Without an NVIDIA card, remove
`gpus: all` from `compose.yaml` and use the `-cpu` models only.

To deploy on a server with a graphics card, see [deploy/README.md](deploy/README.md) (Terraform).

## Add an account

1. On https://my.telegram.org → *API development tools*, create an application and note its **API ID** and **API hash**.
2. In Miarr, "Ajouter un bot": name, number as `+33…`, API ID, API hash.
3. Put your own Telegram identifier in "Administrateurs" to be able to send it commands.
4. "Connexion" tab → "Connecter", type the code received in Telegram, then the two-step password if asked.

The session is kept: a restart does not ask for the code again.

### Automatic reconnection

Shortly after the first connection, Miarr opens a **backup session** for the account (one more device in Telegram) and types its code
itself, read from the main session. If Telegram then closes one of the two, the other receives the new code and Miarr reopens it without
you. Sessions are checked every 30 seconds.

A code is still needed by hand if both sessions are closed at once, and the two-step password if there is one (Miarr does not store it,
and then creates no backup session). A session closed twice within an hour is not reopened: asking for codes in a loop gets an account
blocked.

## Aquarium

Several accounts talk in one Telegram group, each with its persona.

1. Put the accounts in the group, add each one to Miarr with a persona, and connect them.
2. "Aquarium" page: choose the participants, the group, the language (French, English, or that of the last message) and the delay
   between two messages, then "Démarrer".

One account speaks at a time. It reads the last messages of the group; forwarded messages, those of bots and channels, links and
commands are left out. When it is named, it is the one that answers. After a series of messages without a human (configurable), the
conversation waits for someone to speak. Replies are sent as plain text: actions the model writes between asterisks become emojis.

Small models fall into loops, above all when they only talk to each other. A reply that goes round in circles is asked again (three
attempts), such a message of a participant is not given back to the model, and the local server penalizes repetition (`llm/models.ini`).

**Stickers** are independent of messages: at a random interval, a participant sends a sticker from the packs of its account.

## Discussions

The "Discussions" page reads like Telegram: the chats of an account, their last messages, photos and stickers. You can write or send a
sticker in the name of the persona. Opening a chat there does not mark it as read. Animated stickers are shown as still images.

## Local models

| Model | On the processor (`-cpu`) | On the card (`-gpu`) | Note |
|---|---|---|---|
| `gemma-3-4b` | 2 to 4 s, 2.2 GB of RAM | 0.4 s, about 2.9 GB of video memory | the best in French and English |
| `ministral-3b` | 1 to 3 s | under 1 s, about 2.7 GB | light and lively, weaker in French |
| `qwen3.5-4b` | 3 to 5 s | 0.5 s, about 3 GB | tamer tone |

Measured on a Ryzen 7 5800X3D and an RTX 4070, short replies. These are "abliterated" versions (refusals removed): the tone comes from
the persona, and what they write is your responsibility. One model runs at a time; "Arrêter" frees its memory, and a model idle for 15
minutes is put to sleep. Settings are in `llm/models.ini`. Any OpenAI-compatible server works too.

## Telegram commands

Accepted from the account itself and from the administrators of the bot. The `/` prefix is set per bot.

| Command | Effect |
|---|---|
| `/help` | Lists the commands, custom ones included |
| `/ping` | Answers `pong` |
| `/status` | Name, persona, number of active jobs |
| `/persona [name]` | Lists the personas or changes the bot's |
| `/ask <question>` | The persona's answer |
| `/sticker` | Sends a sticker of an installed pack |
| `/pause`, `/resume` | Disables or enables all the jobs of the bot |

## Settings

| Variable | Default | Role |
|---|---|---|
| `MIARR__DATAFOLDER` | `/config` | SQLite database and Telegram sessions |
| `MIARR__TELEGRAM__MODE` | `Real` | `Fake`: simulated Telegram, no network |
| `MIARR__LLM__BASEURL` | `https://api.openai.com/v1` | Any OpenAI-compatible server; `fake`: simulated replies |
| `MIARR__LLM__APIKEY` / `APIKEYFILE` | empty | Key of the model service |
| `MIARR__LLM__DEFAULTMODEL` | `gpt-4o-mini` | Model of the personas that name none (without a local model) |
| `MIARR__LLM__MANAGEMENTURL` | empty | llama.cpp server in router mode, started and stopped from the interface |
| `MIARR__AUTH__USERNAME` / `PASSWORDFILE` | `miarr` / empty | Basic authentication; no password file: none |
| `MIARR__IDENTITY__NAME` / `LOGOFILE` | empty | Name and picture at the bottom of the menu |

## Security

Miarr has no user accounts and reads every chat of the accounts it holds. **Never expose it as is**: put an authenticating reverse proxy
in front, or set a password file. The `/config` volume holds the Telegram sessions (full access to the accounts) and the API hashes:
protect it and back it up. See [SECURITY.md](SECURITY.md).

## Develop

Everything runs in the development image:

```sh
docker build -f Dockerfile.dev -t miarr-dev .
docker run --rm -v "${PWD}:/work" -w /work miarr-dev sh -c "sh scripts/check.sh"     # build and tests
docker run --rm -v "${PWD}:/work" -w /work miarr-dev sh -c "sh scripts/recette.sh"   # end to end
```

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[GPL-3.0](LICENSE).
