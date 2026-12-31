# Security Policy

Miarr holds Telegram sessions, which give full access to the accounts, and reads their chats. We take security reports seriously.

## Reporting a vulnerability

**Do not open a public issue.** Use GitHub's private vulnerability reporting on this repository ("Security" tab, then "Report a
vulnerability"), with the affected version, reproduction steps and the impact. We aim to acknowledge reports within 7 days.

## Supported versions

Until 1.0, only the latest release receives security fixes.

## Security model

- **No user accounts.** Whoever reaches the interface controls every account it holds. Run it behind an authenticating reverse proxy,
  or set `MIARR__AUTH__PASSWORDFILE`. The provided compose file and Terraform code listen on `127.0.0.1` by default.
- Changes need a custom request header, so that a form on another site cannot act through a proxy's sign-in cookie.
- The `/config` volume (database and session files) is the secret of the installation. API hashes are never returned by the API.
- Messages read from Telegram are untrusted text: they go to the language model, which can only answer with text.
- The image runs as a non-root user and has no shell. CI scans for secrets and vulnerable dependencies; the code is analysed by CodeQL.
