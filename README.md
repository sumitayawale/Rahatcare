# RahatCare — Elder care at home (India & UAE)

Elders and families book verified caregivers for **Bathing**, **Nursing** and **Helping Hand** services, with one-tap **SOS**.
Launch markets: **India** (prices in ₹ INR) and the **UAE** (prices in AED). Each user has a country; caregivers only see jobs in their own country.

- `backend/` — ASP.NET Core 8 Web API (EF Core + SQLite for dev, JWT auth, Swagger), xUnit tests
- `frontend/` — React 19 + Vite
- `docs/PLAN.md` — plan from MVP to go-live · `docs/CHANGE_LOG.md` — change requests · `docs/STATUS.md` — status
- `CLAUDE.md` + `.claude/agents/` — team rules and the project-manager / developer / reviewer agents

## Run locally
Needs the .NET 8 SDK and Node 20+.

```bash
cd backend/ElderCare.Api && dotnet run --launch-profile http     # API on http://localhost:5080 (Swagger: /swagger)
```
```bash
cd frontend && npm install && npm run dev                          # app on http://localhost:5173
```
```bash
cd backend && dotnet test
```

> **Upgrading from a copy made before database migrations (CR-010)?** Delete `backend/ElderCare.Api/eldercare.db`
> (and any `eldercare.db-shm` / `eldercare.db-wal`) once. Old databases can't be upgraded; the app stops with a clear
> message if it finds one. The demo data is recreated on the next start.

Demo accounts (only when `Demo:Enabled` is true — on in Development; password `Demo@123`):
- India (Pune): `elder@rahatcare.demo`, `caregiver@rahatcare.demo`
- UAE (Dubai): `elder.dubai@rahatcare.demo`, `caregiver.dubai@rahatcare.demo`
- Admin: `admin@rahatcare.demo`, created only if `Demo:AdminPassword` is set. Local development uses the dev-only
  password `DevAdmin@123` from `appsettings.Development.json`; on a hosted demo set `Demo__AdminPassword` as a secret
  app setting (see `docs/DEPLOY.md`).

The login page shows one-tap elder/caregiver demo buttons when the server reports demo mode (`GET /api/config`).
The approved service catalogue (9 services, INR and AED prices) is always created by a database migration, demo mode or not.

## One deployable (shareable demo)
In a production-style build the API also serves the built React app (one origin). Build it with the `Dockerfile` at the
repo root; see `docs/DEPLOY.md` for `docker run` and Azure App Service steps.

## Database migrations (CR-010)
The schema is managed with EF Core migrations in `backend/ElderCare.Api/Data/Migrations`. The `dotnet-ef` tool is
pinned in `backend/.config/dotnet-tools.json` (no global install): run `cd backend && dotnet tool restore` once.

- **Development:** `Database:MigrateOnStartup` is `true` (`appsettings.Development.json`), so pending migrations are
  applied when the API starts.
- **Production / staging:** `Database:MigrateOnStartup` is `false` (default in `appsettings.json`). Migrations are a
  separate, approved release step. The API refuses to start (with a clear log message) if the database is behind.
- **Changing the model:**
  ```bash
  cd backend
  dotnet ef migrations add <Name> --project ElderCare.Api --output-dir Data/Migrations
  dotnet ef migrations has-pending-model-changes --project ElderCare.Api   # should report no changes afterwards
  ```
  Commit the generated files. `dotnet test` also fails if the model and the latest migration don't match.

**Applying migrations in a release.** Take a backup of the database first.
- *SQLite (today):* EF Core cannot generate idempotent SQL scripts for SQLite, so use a migrations bundle. It applies
  only the migrations that are not yet in `__EFMigrationsHistory` and is safe to run more than once:
  ```bash
  cd backend
  dotnet ef migrations bundle --project ElderCare.Api -o efbundle --force
  ./efbundle --connection "Data Source=/path/to/eldercare.db"
  ```
- *SQL Server / PostgreSQL (later):* generate a reviewable, idempotent script and run it as the release step:
  ```bash
  dotnet ef migrations script --idempotent --project ElderCare.Api -o migrate.sql
  ```

## Screenshots
See `docs/screenshots/`.
