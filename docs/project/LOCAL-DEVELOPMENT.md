# Local Development — Lamma

**Status:** environment facts were detected on 2026-11-10 by read-only checks. The setup steps are [P] until Phase 1 is approved.

## 1. Detected environment (Windows 11 Pro)
| Tool | Detected | Notes |
|---|---|---|
| .NET SDKs | 7.0.401, 8.0.319, 8.0.427, 9.0.100, 9.0.308, 9.0.320 | **No .NET 10 SDK.** The target version is open (OQ-001) |
| dotnet-ef (global) | 9.0.6 | Must match the chosen EF Core major version. Any update is the founder's action |
| Node.js / npm | 22.17.0 / 10.9.2 | Suitable for Vite + React |
| pnpm | not installed | Not required |
| Python | 3.14.6 | Only for serving the prototype |
| SQL Server | Services `MSSQLSERVER` (default instance) and `MSSQL$MSSQLSERVER01` running; SQL Agent for 01 stopped | `sqlcmd` is on PATH, but its version output was empty |
| LocalDB | `MSSQLLocalDB`, `ProjectModels` instances | An option for test DBs |
| Docker | not installed | Testcontainers unavailable |
| Git | 2.47.1 | **Founder-only usage** |

## 2. Viewing the original prototype (reference only)
From `frontend-reference/Lamma-UI-Design/`:
```bash
python serve.py
```
Then open:
- http://127.0.0.1:5180/app/index.html (prototype)
- `#/screens` (screen index)
- `/design-system/components.html` (component catalogue)
- `/docs/ux-architecture.html` (sitemap and journeys)

Do **not** use `python -m http.server`, which truncates files over 64 KB on this machine (per the prototype README). Never edit files in this folder.

## 3. Backend setup (after Phase 1 approval) [P]
- Connection string via user-secrets, run from `src/Lamma.Api`:
  ```bash
  dotnet user-secrets set "ConnectionStrings:Lamma" "Server=localhost;Database=Lamma_Dev;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=False"
  ```
  - Instance choice: the default `localhost`, `localhost\MSSQLSERVER01`, or `(localdb)\MSSQLLocalDB`. The founder decides.
- **Migrations and database updates are executed by the founder only.** The exact commands are provided at each Backend checkpoint (see DATABASE-DESIGN §13).
- The SDK is pinned to 9.0.320 by `global.json` (D-076).
- Trust the dev HTTPS certificate once (founder action): `dotnet dev-certs https --trust`.
- Run the API: `dotnet run --project src/Lamma.Api --launch-profile https` → https://localhost:7101 (http 5101). In Development, OpenAPI is at `/openapi/v1.json` and health at `/health`.
- Emails (D-166): in Development every email (invitation, password reset) is written as an `.html` file to `%TEMP%\lamma-emails` (or `Email:DevOutputPath`), and the log line `DEV ONLY - … email written to …` shows the path and the link. Open the file in a browser to see the branded email.
- Real sending (Brevo, D-166): set `Email:Smtp:Host` = `smtp-relay.brevo.com`, `Email:Smtp:Port` = `587`, `Email:Smtp:FromAddress`, `Email:Smtp:FromName`, and the SMTP login in `Email:Smtp:User` / `Email:Smtp:Password` with user-secrets (`dotnet user-secrets set "Email:Smtp:Password" "…" --project src/Lamma.Api`), never in a committed file. Outside Development without SMTP, sending answers 503 `email.not_configured`. Reliable delivery needs a Lamma domain (OQ-092).
- Platform admin (D-175, D-182): put the admin email in user-secrets, never in a committed file: `dotnet user-secrets set "Platform:AdminEmails:0" "<email>" --project src/Lamma.Api`. Create that account through the landing form and the emailed link; the role is given on registration, on login and at startup. The admin lands on `/admin` and has no business.
- Billing (D-179): `Billing:Cliq:Alias` and `Billing:Cliq:Name` in `appsettings.json` (shown to subscribers, not secret). Reminders (D-186): `Reminders:Enabled` (default `true`) and `Reminders:Hour` (default 9, Amman). Proof files are stored with the product images (`Storage:RootPath`).
- Sign-up is invite-only (`Registration:InviteOnly`, default `true`): accounts come from `POST /api/v1/public/signup` → email link → `POST /api/v1/auth/register`. `POST /api/v1/auth/signup` answers 404 while invite-only.
- Tests: `dotnet test Lamma.sln` (TESTING-STRATEGY §2). Requires LocalDB `MSSQLLocalDB` to be running: `sqllocaldb start MSSQLLocalDB`. Override with the env var `LAMMA_TEST_SQL_SERVER`.
- Recommended database setting (founder action): `ALTER DATABASE Lamma_Dev SET READ_COMMITTED_SNAPSHOT ON;`

### 3a. File storage (Phase 2, D-094)
- Product images are stored under `Storage:RootPath`. When it is empty (the default), the path is `%LOCALAPPDATA%\Lamma\uploads`, outside the repository.
- File names are random. Files are served only through `GET /api/v1/products/{id}/image` after the tenant check.
- Integration tests use a temporary folder per test host and delete it afterwards.
- The production store is decided with OQ-086.

## 4. Frontend setup (Phase 1, implemented)
- Node ≥ 22.12 is required. Package versions are pinned exactly (`save-exact`) to builds that run on the installed Node 22.17. The newest React Router 8 and jsdom 31 need Node 22.22, so they weren't used.
- The dev server runs at http://localhost:5173 and proxies `/api` to https://localhost:7101, so cookies are first-party (D-077). Start the API first.
- `.claude/launch.json` defines `lamma-api` and `lamma-web` for the Claude Code browser preview.
- Commands: `npm run test` (Vitest + MSW, tests only), `npm run lint`, `npm run check:architecture` (layer, public-API and cycle check; see FRONTEND-ARCHITECTURE.md §4), `npm run build`, and `npm run sync:design`, which re-copies the design system from `frontend-reference/` (read-only; only with founder approval of design changes).
- In Development the API writes password-reset links to its console (`App:FrontendBaseUrl` = http://localhost:5173 in `appsettings.Development.json`).

```bash
cd frontend
npm install
npm run dev
```
- `npm install` runs only after the founder approves the dependency list.
- The dev server proxies `/api` to the backend, which keeps the origin same-site for cookie auth (option A).
- Production build: `npm run build`. Tests: `npm run test`.

### 4a. Phase 12-I settings (all optional in Development)
| Setting | Use |
|---|---|
| `DataProtection:KeysPath` | Folder for the sign-in keys. Empty = framework default. In production: a persistent folder outside the web root, readable only by the app |
| `ForwardedHeaders:KnownProxies` / `KnownNetworks` | Only behind a reverse proxy: its IP or network (CIDR) |
| Health | `https://localhost:7101/health` (alive) and `/health/ready` (database) |
| Logs | Development keeps the readable console; any other environment writes one JSON object per line |
| Performance check | `$env:LAMMA_PERF = "1"; dotnet test tests/Lamma.Api.IntegrationTests --filter HardeningPerfTests` seeds a two-year store in a throwaway database and prints timings (several minutes) |

## 5. Secrets & configuration rules
- Never commit connection strings with credentials, signing keys, or provider API keys.
- Use `appsettings.Development.json` only for non-secret settings.
- A `.gitignore` covering `bin/`, `obj/`, `node_modules/`, `dist/`, `*.user`, and `.env*` is proposed for Phase 1. The founder commits it.
