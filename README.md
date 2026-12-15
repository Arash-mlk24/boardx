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

![The BoardX board: six lists with cards for product items, technical tasks and support reports](docs/screenshots/board.png)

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

Back up from the host (works for `docker run` and Compose, both name the container `boardx`). Stop the container first so the database file is not copied mid-write:

```bash
docker stop boardx
docker run --rm --volumes-from boardx -v "$PWD":/backup alpine \
  tar czf /backup/boardx-backup-$(date +%F).tgz -C /app data
docker start boardx
```

To restore, stop the container, empty the volume and unpack the archive into it:

```bash
docker stop boardx
docker run --rm --volumes-from boardx -v "$PWD":/backup alpine \
  sh -c 'rm -rf /app/data/* && tar xzf /backup/boardx-backup-YYYY-MM-DD.tgz -C /app'
docker start boardx
```

If you mount a host folder instead of a named volume, it must be writable by the container's non-root `app` user (UID 1654).
The automatic backup in **Settings** sends a copy of the database to Telegram or email; it does not include `keys/`.

### Forgot the admin password?

Restart the container once with `BOARDX_ADMIN_RESET=true` plus the new `BOARDX_ADMIN_USERNAME` / `BOARDX_ADMIN_PASSWORD`, then remove `BOARDX_ADMIN_RESET`.

## Deploying on a server

You need a server with Docker, a domain name pointing at it, and ports 80 and 443 open.

BoardX itself speaks plain HTTP on port 8080 and trusts the `X-Forwarded-*` headers it receives, so **never publish port 8080 to the internet**. Put a reverse proxy in front for HTTPS and keep 8080 on the Docker network (or on `127.0.0.1` only).

### Docker Compose with Caddy (automatic HTTPS)

Caddy gets and renews the certificate for you. Create a folder with these two files, plus the `.env` from [.env.example](.env.example):

`docker-compose.yml`

```yaml
services:
  boardx:
    image: ghcr.io/arash-mlk24/boardx:0.5        # pin a version, see "Upgrading"
    restart: unless-stopped
    container_name: boardx
    env_file: .env
    volumes:
      - boardx-data:/app/data

  caddy:
    image: caddy:2
    restart: unless-stopped
    ports:
      - "80:80"
      - "443:443"
    volumes:
      - ./Caddyfile:/etc/caddy/Caddyfile:ro
      - caddy-data:/data

volumes:
  boardx-data:
  caddy-data:
```

`Caddyfile`

```
boards.example.com {
    reverse_proxy boardx:8080
}
```

Then `docker compose up -d` and open `https://boards.example.com`. Replace the domain with yours, and set `BOARDX_ADMIN_USERNAME`, `BOARDX_ADMIN_PASSWORD` and `BOARDX_ORG_NAME` in `.env`. Leave `BOARDX_HTTPS_REDIRECT` off: Caddy already redirects HTTP to HTTPS.

### Nginx or another proxy

BoardX is a Blazor Server app, which keeps a WebSocket open for every browser tab. Your proxy must pass WebSocket upgrades and not time out idle connections. For Nginx (HTTPS configured as usual), the location block is:

```nginx
location / {
    proxy_pass http://127.0.0.1:8080;      # publish the container as -p 127.0.0.1:8080:8080
    proxy_http_version 1.1;
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection "upgrade";
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $scheme;
    proxy_read_timeout 1h;
}
```

If pages load but nothing reacts to clicks, the WebSocket is being blocked by the proxy.

### Checking that it runs

`GET /health` returns `ok` without signing in, so use it for uptime monitors. `docker logs boardx` shows startup and any database update.

## Upgrading

BoardX is one container plus one data volume, so updating means running a newer image against the same volume. The database updates itself when the new version starts; you do not run anything by hand.

**Images** are published to `ghcr.io/arash-mlk24/boardx` for every release:

| Tag | Meaning |
|---|---|
| `0.5.0` | Exactly that release. Never changes. |
| `0.5` | The newest `0.5.x` patch release. |
| `latest` | The newest full release (pre-releases never move it). |

While BoardX is on `0.x`, a minor version (`0.5` to `0.6`) can add features and change behaviour, so read the [changelog](CHANGELOG.md) before you move up. Patch releases (`0.4.1` to `0.4.2`) are fixes. For a server people depend on, pin `0.4` (or an exact version) instead of `latest` and move up on purpose.

**Steps**

1. Read the [changelog](CHANGELOG.md) for the versions between yours and the new one.
2. Back up the data volume (see [Your data](#your-data)). Database updates only go forward, so this backup is also your way back.
3. Pull the new image and restart.

   With Compose, after changing the tag in `docker-compose.yml` if you pinned one:

   ```bash
   docker compose pull
   docker compose up -d
   ```

   With plain Docker, run the same command you used to start it, with the new tag:

   ```bash
   docker pull ghcr.io/arash-mlk24/boardx:0.5.0
   docker stop boardx && docker rm boardx
   docker run -d --name boardx -p 8080:8080 --env-file .env -v boardx-data:/app/data \
     ghcr.io/arash-mlk24/boardx:0.5.0
   ```

4. Check `docker logs boardx` and open the site. The admin variables only matter on the very first start, so existing accounts and data are untouched.

**Rolling back.** The database update cannot be undone by starting an older image. To go back, stop the container, restore the backup from step 2 into the volume and start the older image tag.

**Building from source instead?** `git pull`, then `docker build -t boardx .` and recreate the container the same way.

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
