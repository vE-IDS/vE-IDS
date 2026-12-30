# vE-IDS

Cloudflare Workers renders the landing page at `/`. SvelteKit renders `/dashboard` in the browser. The dashboard connects directly to the ASP.NET Core Minimal API (.NET 10) over HTTP and SignalR. Compose runs the API and PostgreSQL on the API host.

## Local setup

Use .NET 10 SDK, Node 26.15.1+, and pnpm 12.31.0. Backend configuration lives in `backend/src/vEIDS.Api/appsettings.json` and `appsettings.Development.json`. Put local secrets (such as `JWT_SECRET`, `VATSIM_CLIENT_ID`, and `VATSIM_CLIENT_SECRET`) in the gitignored `backend/src/vEIDS.Api/appsettings.Local.json`, `dotnet user-secrets`, or environment variables. Generate a value for `JWT_SECRET` with `openssl rand -hex 32` and keep it stable between restarts.

Frontend configuration lives in `frontend/.env` (copy `frontend/.env.example` to `frontend/.env` if needed).

For VATSIM sign-in, register a [VATSIM Connect development app](https://auth-dev.vatsim.net) with callback `http://localhost:3001/api/auth/callback/vatsim`. Fill in `VATSIM_CLIENT_ID` and `VATSIM_CLIENT_SECRET`. The dashboard requires a verified VATSIM session. A failed session check returns the user to the sign-in screen. The weather endpoints and SignalR feed remain public.

### Development with Docker

From the repo root, start the full stack and open http://localhost:3000.

```sh
docker compose -f compose.yaml -f compose.dev.yaml up --build
```

Vite hot-reloads frontend source changes. `dotnet watch` hot-reloads backend source changes inside the `dev` stage container (`bin/` and `obj/` are isolated in anonymous volumes so host builds stay clean). Rerun the command after dependency, configuration, or environment changes.

Stop the dev stack with `docker compose -f compose.yaml -f compose.dev.yaml down`. This keeps the database volume. The base `docker compose up -d --build` runs only the API and database. Both modes share the same project and database by default.

The API ensures the `users` and `sessions` tables exist at startup (matching the existing PostgreSQL schema). The database credentials in Compose are for local development.

### Development on the host

Alternatively, start only the database in Docker and run the two development servers in separate terminals.

```sh
docker compose up -d --wait db
dotnet run --project backend/src/vEIDS.Api
# In a second terminal
pnpm --dir frontend install
pnpm --dir frontend dev
```

On startup, the API reads `appsettings.json`, `appsettings.{Environment}.json`, optional `appsettings.Local.json`, and environment variables (environment variables take precedence). The API applies pending EF Core migrations on startup. Run `dotnet run -- --migrate` from `backend/src/vEIDS.Api` to apply migrations and exit.

The first migration supports empty databases and the original users and sessions tables. Existing users receive the migration time for both timestamps. Back up existing databases first, since reverting the initial migration requires restoring a backup.

After changing the model, run `dotnet tool restore` and `dotnet ef migrations add MigrationName` from `backend/src/vEIDS.Api`. Review and commit the migration and model snapshot together.

## Cloudflare Workers and a separate API host

The API allows credentialed requests from `APP_ORIGIN`. Set `CORS_ORIGINS` to a comma-separated list of additional trusted origins if needed. Development settings include loopback aliases and Vite ports. OAuth always returns to `APP_ORIGIN`.

Use sibling HTTPS domains such as `ids.example.net` and `api.example.net`. Replace the examples with your actual domains. A workers.dev URL and an unrelated API domain are cross-site, so the SameSite=Lax authentication cookie will not accompany dashboard requests.

1. In the root API environment set `APP_ORIGIN=https://ids.example.net` and `API_ORIGIN=https://api.example.net`. Configure VATSIM Connect with `https://api.example.net/api/auth/callback/vatsim` and the matching provider credentials. Keep JWT and database secrets on the API host.
2. On your server route HTTPS and WebSocket upgrades (including `/hubs/atis`) for the API domain to the .NET API on loopback port 3001. Configure production database credentials before using the local Compose template on a server.
3. Set the Cloudflare project root to `frontend`. Set **build variable** `PUBLIC_API_URL=https://api.example.net`. Build with `pnpm build` and deploy with `pnpm exec cf deploy --prebuilt`. Attach the frontend custom domain to the Worker named in `cloudflare.config.ts`. Rebuild when the API URL changes.
4. For CLI deployment from an authenticated development machine use `PUBLIC_API_URL=https://api.example.net pnpm --dir frontend run deploy`. To inspect the build without uploading, run `pnpm exec cf deploy --prebuilt --dry-run` from the frontend directory after building.

## Browser API

- `GET /api/atis/KATL` combines split ATIS stations with the airport name and METAR. SignalR (`/hubs/atis`) sends `atis:changed` with changed airport identifiers. The client refreshes matching rows and polls every minute for METAR updates and recovery. Airport selections and compact mode stay in browser storage.
- `GET /api/auth/login` starts OAuth. The API validates state, exchanges the code, reads the profile, then discards the VATSIM access token. A seven-day local HS256 JWT goes in an HttpOnly, SameSite=Lax cookie. The HTTPS API origin enables Secure cookies. The API redirects back to the frontend dashboard after the callback.
- `GET /api/auth/session` returns the current user or null. The API verifies the JWT and looks up its SHA-256 hash in Postgres via EF Core. Frontend-origin `POST /api/auth/logout` revokes the session and clears the cookie. Weather and SignalR updates are public.

## API contracts

Building `backend/src/vEIDS.Api` automatically emits `backend/openapi/vEIDS.Api.json` (via `Microsoft.AspNetCore.OpenApi` and `Microsoft.Extensions.ApiDescription.Server`). In Development mode, the API also serves the live document at `/openapi/v1.json`.

Regenerate frontend TypeScript contracts from the OpenAPI spec:

```sh
pnpm --dir frontend generate:api
# Or rebuild the .NET API and regenerate in one step:
pnpm --dir frontend generate:api:all
```

Generated types live in `frontend/src/lib/api.types.ts` and are re-exported from `frontend/src/lib/api.ts`.

## Checks

Run `dotnet test backend/vEIDS.slnx`, `pnpm --dir frontend check`, `pnpm --dir frontend lint`, `pnpm --dir frontend test`, and `pnpm --dir frontend build`. Browser tests use Playwright Chromium.

## Archive source

The landing background, palette, ATIS parser, weather helpers, types and tests were adapted from [vE-IDS-archive at 3728df8](https://github.com/vE-IDS/vE-IDS-archive/tree/3728df8279984561c3828360bd6e7d79d9cf7bb9). SvelteKit renders the Svelte port of the archived dashboard grid, toolbar, clock, footer, Timers, Notes and Airports panels at /dashboard. Layouts and panel settings are saved in browser storage on this device. The ASP.NET API supplies sessions and weather, with SignalR updates and one-minute polling. Chart, map and administration services are unavailable in this API. See the [archive's GPL v3 license](frontend/ARCHIVE-LICENSE.txt).
