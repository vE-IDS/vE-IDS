# vE-IDS

Cloudflare Workers renders the landing page at `/`. SvelteKit renders `/dashboard` in the browser. The dashboard connects directly to Fastify over HTTP and Socket.IO. Compose runs Fastify and PostgreSQL on the API host.

## Local setup

Use Node 26.15.1+ and pnpm 12.31.0. For a fresh checkout, run these commands from the repository root.

```sh
cp backend/.env.example backend/.env
cp frontend/.env.example frontend/.env
```

The frontend only needs `PUBLIC_API_URL`. Keep database and authentication settings in `backend/.env`. If upgrading from the old setup, move the root `.env` to `backend/.env` to retain your settings. Generate a value for `JWT_SECRET` on first setup with `openssl rand -hex 32`. Keep it private and stable between restarts.

For VATSIM sign-in, register a [VATSIM Connect development app](https://auth-dev.vatsim.net) with callback `http://localhost:3001/api/auth/callback/vatsim`. Fill in `VATSIM_CLIENT_ID` and `VATSIM_CLIENT_SECRET`. The public dashboard works without these credentials.

### Development with Docker

From the repo root, start the full stack and open http://localhost:3000.

```sh
docker compose -f compose.yaml -f compose.dev.yaml up --build
```

Vite hot-reloads frontend source changes. Node restarts Fastify when imported backend files change. Source directories are mounted read-only inside the containers. Edit them on the host. After adding a migration, restart the API to apply it. Rerun the command after dependency, configuration or environment changes.

Stop the dev stack with `docker compose -f compose.yaml -f compose.dev.yaml down`. This keeps the database volume. The base `docker compose up -d --build` runs only the API and database. Both modes share the same project and database by default.

Compose applies migrations before starting Fastify. The database credentials in Compose are for local development. The root Compose project has a separate database volume from the old frontend project.

### Development with Node on the host

Alternatively, start only the database in Docker and run the two development servers in separate terminals.

```sh
docker compose up -d --wait db
pnpm --dir backend install
pnpm --dir frontend install
pnpm --dir backend db:migrate
pnpm --dir backend dev
# In a second terminal
pnpm --dir frontend dev
```

On an existing PostgreSQL volume, changing `POSTGRES_DB` does not create a new database. If `veids` is missing, run `createdb -h localhost -p 5433 -U postgres veids` once before migrating.

Host-side Drizzle and Fastify use `DATABASE_URL` from `backend/.env`. Host connections use `localhost:5433/veids`. Compose overrides the URL to reach PostgreSQL at `db:5432`. After editing `backend/src/db/schema.ts`, run `pnpm --dir backend db:generate` and review the migration before applying it.

## Cloudflare Workers and a separate API host

Use sibling HTTPS domains such as `ids.example.net` and `api.example.net`. Replace the examples with your actual domains. A workers.dev URL and an unrelated API domain are cross-site, so the SameSite=Lax authentication cookie will not accompany dashboard requests.

1. In `backend/.env` set `APP_ORIGIN=https://ids.example.net` and `API_ORIGIN=https://api.example.net`. Configure VATSIM Connect with `https://api.example.net/api/auth/callback/vatsim` and the matching provider credentials. Keep JWT and database secrets on the API host.
2. On your server route HTTPS and WebSocket upgrades for the API domain to Fastify on loopback port 3001. Configure production database credentials before using the local Compose template on a server.
3. Set the Cloudflare project root to `frontend`. Set **build variable** `PUBLIC_API_URL=https://api.example.net`. Build with `pnpm build` and deploy with `pnpm exec cf deploy --prebuilt`. Attach the frontend custom domain to the Worker named in `cloudflare.config.ts`. Rebuild when the API URL changes.
4. For CLI deployment from an authenticated development machine use `PUBLIC_API_URL=https://api.example.net pnpm --dir frontend run deploy`. To inspect the build without uploading, run `pnpm exec cf deploy --prebuilt --dry-run` from the frontend directory after building.

## Browser API

- `GET /api/atis/KATL` combines split ATIS stations with the airport name and METAR. Socket.IO sends `atis:changed` with changed airport identifiers. The client refreshes matching rows and polls every minute for METAR updates and recovery. Airport selections and compact mode stay in browser storage.
- `GET /api/auth/login` starts OAuth. Fastify validates state, exchanges the code, reads the profile, then discards the VATSIM access token. A seven-day local JWT goes in an HttpOnly, SameSite=Lax cookie. The HTTPS API origin enables Secure cookies. Fastify redirects back to the frontend dashboard after the callback.
- `GET /api/auth/session` returns the current user or null. Fastify checks the JWT with jose and looks up its hash in Postgres. Frontend-origin `POST /api/auth/logout` revokes the session and clears the cookie. Weather and Socket.IO updates are public.

## Checks

Run `pnpm --dir backend check`, `pnpm --dir backend test`, `pnpm --dir frontend check`, `pnpm --dir frontend lint`, `pnpm --dir frontend test` and `pnpm --dir frontend build`. Browser tests use Playwright Chromium. Set `TEST_DATABASE_URL` to a disposable Postgres database to also run the mocked OAuth integration test. It applies migrations and writes a test user.

## Archive source

The landing background, palette, ATIS parser, weather helpers, types and tests were adapted from [vE-IDS-archive at 3728df8](https://github.com/vE-IDS/vE-IDS-archive/tree/3728df8279984561c3828360bd6e7d79d9cf7bb9). The port changes parsing, integrates the Fastify feed and replaces the React panel with Svelte. See the [archive's GPL v3 license](frontend/ARCHIVE-LICENSE.txt).