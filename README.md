# BoardX

[![CI](https://github.com/Arash-mlk24/boardx/actions/workflows/ci.yml/badge.svg)](https://github.com/Arash-mlk24/boardx/actions/workflows/ci.yml)

A lightweight, self-hosted Kanban board with a built-in document library, for small teams.
Run it with one Docker command; your data stays on your server.

- **Kanban board**: Discovery / To Do / In Progress / Review / Testing / Done (each type only sees the lists it uses), drag and drop, priorities, due dates, assignees, labels and blockers
- **Work hierarchy**: business requirements and support reports, product items and technical tasks, with parent status rolling up from children and a requirements progress view
- **Multiple boards** with their own key prefix (`BX-42`) and optional sprints: backlog planning, story points, WIP limits, burndown report
- **My work**: a home page with your items, due dates, mentions and what changed since your last visit
- **GitLab / HamGit webhook** that moves items to Review and Done from merge requests
- **Work log**: log time periods on items; admins get a Time page with hours per person and period
- **Private tasks**: visible only to you and the people you share them with (view or edit)
- **Roles**: Admin, Member, Product manager, Developer and Support agent decide which item types and pages each person can see and use (a support agent only sees and files support reports, from a simple Support page)
- **Release notes**: finished product items for a period, copied as Markdown
- **Support dashboard**: open reports by age and list, weekly flow and time to done
- **Bulk actions**: select several cards and move, assign, prioritise, sprint or label them at once
- **Saved views**: name and reuse your favourite board filters
- **Triage**: a queue of unstarted support reports to turn into product items or close with a reason
- **Attachments**: screenshots, logs and other files on items, comments and support reports
- **Docs**: upload Markdown and PDF files into collections and link them to tasks
- **Notifications and backups**: Telegram and/or email, plus an automatic database backup every 12 hours
- **English and Persian (فارسی)**, with full right-to-left layout
- **Gregorian and Jalali calendars**, chosen separately from the language
- **Simple to run**: one container, one SQLite file, no external database

> Screenshot coming soon.

## Quick start (Docker)

```bash
docker run -d --name boardx -p 8080:8080 \
  -e BOARDX_ADMIN_USERNAME=admin \
  -e BOARDX_ADMIN_PASSWORD='choose-a-strong-password' \
  -e BOARDX_ORG_NAME='My Company' \
  -v boardx-data:/app/data \
  ghcr.io/arash-mlk24/boardx:latest
```

Open <http://localhost:8080> and sign in with the admin username and password you set.

### With Docker Compose

```bash
cp .env.example .env    # then edit .env
docker compose up -d
```

See [docker-compose.yml](docker-compose.yml).

## Configuration

All settings are environment variables. Only the admin username and password are required, and only on first start.

| Variable | Default | Description |
|---|---|---|
| `BOARDX_ADMIN_USERNAME` | (none) | Admin account created on first start. |
| `BOARDX_ADMIN_PASSWORD` | (none) | Its password, at least 8 characters. Change it later in the app. |
| `BOARDX_ORG_NAME` | `BoardX` | Name shown in the sidebar, login page, browser tab and email sender. |
| `BOARDX_DEFAULT_LANGUAGE` | `en` | `en` or `fa`. Each user can override it in the profile card (top right). |
| `BOARDX_DEFAULT_CALENDAR` | `Gregorian` | `Gregorian` or `Jalali`. Each user can override it in the profile card (top right). |
| `BOARDX_DATA_PATH` | `/app/data` (Docker) | Folder for the database and encryption keys. **Mount a volume here.** |
| `BOARDX_ADMIN_RESET` | `false` | Set `true` for one start to reset the admin's username and password from the variables above. |
| `BOARDX_HTTPS_REDIRECT` | `false` | Redirect HTTP to HTTPS. Leave off behind a reverse proxy that handles HTTPS. |
| `BOARDX_ALLOW_INSECURE_TLS` | `false` | Skip certificate checks for outgoing Telegram calls. Only for proxies that re-sign traffic. |

Telegram, email and backup settings are configured in the app under **Settings** (admins only). Secrets are stored encrypted.

### Your data

Everything lives in the `/app/data` volume: the SQLite database (`boardx.db`) and the encryption keys (`keys/`).
**Back up the whole folder.** Without `keys/`, saved Telegram/email passwords can't be decrypted and everyone is logged out.

### HTTPS

BoardX listens on plain HTTP port 8080. To serve it on the internet, put a reverse proxy such as Caddy, Nginx or Traefik in front of it to handle HTTPS. BoardX trusts the proxy's forwarded headers.

### Forgot the admin password?

Restart the container once with `BOARDX_ADMIN_RESET=true` plus the new `BOARDX_ADMIN_USERNAME` / `BOARDX_ADMIN_PASSWORD`, then remove `BOARDX_ADMIN_RESET`.

## Building from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/Arash-mlk24/boardx.git
cd boardx
dotnet run --project BoardX
```

Development settings (admin `admin` / `admin12345`) come from `BoardX/Properties/launchSettings.json`, and data goes to `BoardX/App_Data/`.

Build the Docker image yourself:

```bash
docker build -t boardx .
```

## Tech stack

.NET 10, Blazor Server, Entity Framework Core with SQLite, Tailwind CSS. No JavaScript framework.

## Contributing

Contributions are welcome, including new translations. See [CONTRIBUTING.md](CONTRIBUTING.md).
To report a security problem, read [SECURITY.md](SECURITY.md) instead of opening a public issue.

## License

[MIT](LICENSE)
