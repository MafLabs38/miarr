# Miarr

Several Telegram accounts (one "bot" = one phone number) run by **one application**: .NET 10 API (`src/Miarr`), SQLite with Dapper,
React front end (`frontend`), one container. A small language model runs beside it (llama.cpp).

Code, names, comments and commits in English. Texts shown to the user in French.

## Commands (everything runs in the development image)

```sh
docker build -f Dockerfile.dev -t miarr-dev .
docker run --rm -v "${PWD}:/work" -w /work miarr-dev sh -c "sh scripts/check.sh"      # build, tests, lint: must print CHECK OK
docker run --rm -v "${PWD}:/work" -w /work miarr-dev sh -c "sh scripts/check.sh back"  # or front
docker run --rm -v "${PWD}:/work" -w /work miarr-dev sh -c "sh scripts/recette.sh"     # end to end, simulated Telegram
docker compose up -d --build                                                           # http://localhost:8586
```

## Architecture

- One file, one class (small records of one subject may share a file). Services are registered in `Program.cs`; a group of endpoints is a
  static class in `Api/`, called from `Api/Endpoints.cs`.
- `TL` and `WTelegram` types stay inside `src/Miarr/Telegram`, behind `ITelegramSession`. `Fake*` classes simulate it for tests.
- Time always comes from `TimeProvider`. Dates are stored as ISO 8601 UTC.
- The front end has no router and no store: hash routes, `useLoad`, plain CSS in `frontend/src/styles/theme.css`, in the layout of the
  other *arr applications (header, sidebar, lab badge at the bottom).
- Pin versions; no new package without a reason.

## Git

`develop` (integration, squash) and `main` (production, merge commit) are protected: pull requests only. Conventional Commits; the pull
request title is the commit. Repository settings are managed as code, never edit them in the UI or with `gh api`.

## Never

- Commit a real phone number, `api_hash`, login code, key, session file or anything about a particular installation.
- Delete, skip or weaken a test to make it pass.
- Run two copies of the same Telegram session at once (Telegram revokes it): stop an instance before moving its `/config` elsewhere.
