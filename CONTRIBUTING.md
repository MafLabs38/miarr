# Contributing

- Branches `feature/…`, `fix/…`, `chore/…` from `develop`; pull requests into `develop`. No direct push.
- The title of a pull request is a [Conventional Commit](https://www.conventionalcommits.org/): it becomes the commit on `develop` and
  decides the next version ([docs/releasing.md](docs/releasing.md)).
- Code, names, comments and commits in English; texts shown to the user in French.
- `sh scripts/check.sh` must print `CHECK OK`, with no warning. Never weaken a test to make it pass.
- Never commit a phone number, an `api_hash`, a login code, a key or a session file.
