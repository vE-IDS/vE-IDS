# vE-IDS

Cloudflare Workers renders the landing page at `/`. SvelteKit renders `/dashboard` in the browser. The dashboard connects directly to ASP.NET Core over HTTP and SignalR. Compose runs ASP.NET Core and PostgreSQL on the API host.

## Local setup

Use the .NET 10 SDK, Node 26.15.1+ and pnpm 12.31.0. For a fresh checkout, run these commands from the repository root.

```sh
cp backend/src/vEIDS.Api/appsettings.Local.json.example backend/src/vEIDS.Api/appsettings.Local.json
cp frontend/.env.example frontend/.env
```

The frontend only needs `PUBLIC_API_URL`. Keep database and authentication settings in `backend/src/vEIDS.Api/appsettings.Local.json`. Generate a value for `JWT_SECRET` on first setup with `openssl rand -hex 32`. Keep it private and stable between restarts.

For VATSIM sign-in, register a [VATSIM Connect development app](https://auth-dev.vatsim.net) with callback `http://localhost:3001/api/auth/callback/vatsim`. Fill in `VATSIM_CLIENT_ID` and `VATSIM_CLIENT_SECRET`. Dashboard sign-in requires these credentials. Weather endpoints and SignalR require a signed-in session.

### Development with Docker

From the repo root, start the full stack and open http://localhost:3000.

```sh
docker compose -f compose.yaml -f compose.dev.yaml up --build
```

Vite hot-reloads frontend source changes. `dotnet watch` reloads the API when backend files change. Edit them on the host. After adding a migration, restart the API to apply it. Rerun the command after dependency, configuration or environment changes.

Stop the dev stack with `docker compose -f compose.yaml -f compose.dev.yaml down`. This keeps the database volume. The base `docker compose up -d --build` runs only the API and database. Both modes share the same project and database by default.

The API applies pending EF Core migrations at startup. The database credentials in Compose are for local development. The root Compose project has a separate database volume from the old frontend project.

### Development on the host

Alternatively, start only the database in Docker and run the two development servers in separate terminals.

```sh
docker compose up -d --wait db
pnpm --dir frontend install
dotnet watch --project backend/src/vEIDS.Api run
# In a second terminal
pnpm --dir frontend dev
```

On an existing PostgreSQL volume, changing `POSTGRES_DB` does not create a new database. If `veids` is missing, run `createdb -h localhost -p 5433 -U postgres veids` once before migrating.

The API reads defaults from `appsettings.json`, then environment-specific settings, then `appsettings.Local.json`. Environment variables take precedence. Compose mounts the local file read-only in the runtime container. Keep it out of Git and published builds. Host connections use `localhost:5433/veids`. Compose overrides the URL to reach PostgreSQL at `db:5432`.

To generate an EF migration after editing the model, run these commands from the repository root. Review the resulting migration before restarting the API.

```sh
cd backend
dotnet tool restore
dotnet ef migrations add MigrationName --project src/vEIDS.Api
```

## TypeScript contracts

Run `pnpm --dir frontend generate:api:all` to regenerate both HTTP and SignalR types. For hub changes alone, use `pnpm --dir frontend generate:hubs`. Commit the generated files with the contract change.

The generator reads public `Hub<TClient>` classes with a `Route` constant. Define server-to-browser events on the client interface and browser-to-server methods on the hub. It supports scalar values and arrays. Extend `Ts` in `backend/tools/HubTypes/Program.cs` for new payload types. The dashboard uses `createAtisHub` from `frontend/src/lib/hubs.types.ts`.

## Cloudflare Workers and a separate API host

Use sibling HTTPS domains such as `ids.example.net` and `api.example.net`. Replace the examples with your actual domains. A workers.dev URL and an unrelated API domain are cross-site, so the SameSite=Lax authentication cookie will not accompany dashboard requests.

1. In the API host configuration, set `APP_ORIGIN` to `https://ids.example.net` and `API_ORIGIN` to `https://api.example.net`. Configure VATSIM Connect with `https://api.example.net/api/auth/callback/vatsim` and the matching provider credentials. Keep JWT and database secrets on the API host.
2. On your server route HTTPS and WebSocket upgrades for the API domain to ASP.NET Core on loopback port 3001. Configure production database credentials before using the local Compose template on a server.
3. Set the Cloudflare project root to `frontend`. Set **build variable** `PUBLIC_API_URL=https://api.example.net`. Build with `pnpm build` and deploy with `pnpm exec cf deploy --prebuilt`. Attach the frontend custom domain to the Worker named in `cloudflare.config.ts`. Rebuild when the API URL changes.
4. For CLI deployment from an authenticated development machine use `PUBLIC_API_URL=https://api.example.net pnpm --dir frontend run deploy`. To inspect the build without uploading, run `pnpm exec cf deploy --prebuilt --dry-run` from the frontend directory after building.

## Browser API

- `GET /api/atis/KATL` combines split ATIS stations with the airport name and METAR. SignalR at `/hubs/atis` sends `AtisChanged` with changed airport identifiers. The client refreshes matching rows and polls every minute for METAR updates and recovery. Airport selections and compact mode stay in browser storage.
- `GET /api/auth/login` starts OAuth. ASP.NET Core validates state, exchanges the code, reads the profile, then discards the VATSIM access token. A seven-day local JWT goes in an HttpOnly, SameSite=Lax cookie. The HTTPS API origin enables Secure cookies. ASP.NET Core redirects back to the frontend dashboard after the callback.
- `GET /api/auth/session` returns the current user or null. ASP.NET Core checks the JWT and looks up its hash in Postgres. Frontend-origin `POST /api/auth/logout` revokes the session and clears the cookie. Weather and SignalR requests without a valid session return 401.

## Checks

Run `dotnet test backend/vEIDS.slnx`, `pnpm --dir frontend check`, `pnpm --dir frontend lint`, `pnpm --dir frontend test` and `pnpm --dir frontend build`. Browser tests use Playwright Chromium. API tests use an in-memory database and mocked upstream services.

## Archive source

The landing background, palette, ATIS parser, weather helpers, types and tests were adapted from [vE-IDS-archive at 3728df8](https://github.com/vE-IDS/vE-IDS-archive/tree/3728df8279984561c3828360bd6e7d79d9cf7bb9). The port changes parsing, integrates the ASP.NET Core feed and replaces the React panel with Svelte. See the [archive's GPL v3 license](frontend/ARCHIVE-LICENSE.txt).