# RahatCare — Elder care at home (India & UAE)

Elders and families book verified caregivers for **Bathing**, **Nursing** and **Helping Hand** services, with one-tap **SOS**.
Launch markets: **India** (prices in ₹ INR) and the **UAE** (prices in AED). Each user has a country; caregivers only see jobs in their own country.

## Live demo in GitHub Codespaces
*Demo only — never enter real personal or health data.*

1. On GitHub open **sumitayawale/rahatcare** → green **Code** button → **Codespaces** tab → **Create codespace on main**.
2. Wait a few minutes. The first time it installs .NET 8 and Node and builds the app; then the demo starts by itself in
   the terminal and a new browser tab opens with RahatCare *(to confirm on first run)*. If no tab opens: **Ports** tab →
   port **5080 "RahatCare demo"** → click the globe icon.
3. Log in with the demo buttons on the login page (password `Demo@123`): elder or caregiver in Pune or Dubai, or the
   Dubai family member whose mother lives in Pune.
   **Admin:** `admin@rahatcare.demo` with a password that is **new every time the demo starts**. It is shown in the
   codespace terminal in a box ("Admin login: …") and saved in `.demo/admin-password.txt` (not committed). To keep
   the same admin password, add a Codespaces secret `DEMO_ADMIN_PASSWORD` for this repository (GitHub → Settings →
   Codespaces → Secrets); use a strong password of at least 12 characters (the terminal warns if it is shorter).
4. **To share with someone** *(to confirm on first run)*: **Ports** tab → right-click port **5080** → **Port visibility**
   → **Public**, then right-click again → **Copy Local Address** and send that link. Anyone with the link can open the
   demo while the codespace is running; set it back to Private when you are done. If **Public** is not offered, an
   organisation policy may block public ports.
5. **Stop the codespace afterwards** to save your free Codespaces hours: github.com/codespaces → **…** → **Stop
   codespace** (it also stops by itself after a while without use).

The demo data, the login sessions and the admin password are reset every time the demo starts. Because every visitor
comes through the same Codespaces proxy, the demo allows 60 login attempts per minute in total (normally 10 per
visitor). The demo runs in the production-like `Demo` environment (no Swagger page; CR-044). To restart it by hand: `bash scripts/demo.sh` in the
terminal (`PORT=5199 bash scripts/demo.sh` for another port).

- `backend/` — ASP.NET Core 8 Web API (EF Core + SQLite, cookie-based login, Swagger), xUnit tests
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
The same suite also runs on a real PostgreSQL (CR-043). The user needs `CREATEDB`; each test class gets its own
database, dropped afterwards. The connection string stays in your shell, never in git:
```bash
cd backend && ELDERCARE_TEST_DB=postgres ELDERCARE_TEST_PG="Host=127.0.0.1;Username=<user>;Password=<password>;Database=postgres" dotnet test
```
A handful of SQLite-only tests (old migration history, WAL settings) are skipped in that run.

> **Upgrading from a copy made before database migrations (CR-010)?** Delete `backend/ElderCare.Api/eldercare.db`
> (and any `eldercare.db-shm` / `eldercare.db-wal`) once. Old databases can't be upgraded; the app stops with a clear
> message if it finds one. The demo data is recreated on the next start.

Demo accounts (only when `Demo:Enabled` is true — on in Development; password `Demo@123`):
- India (Pune): `elder@rahatcare.demo`, `caregiver@rahatcare.demo`
- UAE (Dubai): `elder.dubai@rahatcare.demo`, `caregiver.dubai@rahatcare.demo`
- Family (CR-019): `family.dubai@rahatcare.demo` — lives in Dubai and manages their mother in Pune, who is on the
  "Parents in India — Care Plan" (AED 499 / month). The mother has no login of her own.
- Admin: `admin@rahatcare.demo`, created only if `Demo:AdminPassword` is set. Local development uses the dev-only
  password `DevAdmin@123` from `appsettings.Development.json`; on a hosted demo set `Demo__AdminPassword` as a secret
  app setting (see `docs/DEPLOY.md`).

The login page shows one-tap elder/caregiver/family demo buttons when the server reports demo mode (`GET /api/config`).
The approved service catalogue (9 services, INR and AED prices) is always created by a database migration, demo mode or not.

## Login and sessions
- **Cookies, not localStorage (CR-009):** after login the server sets two `httpOnly`, `SameSite=Strict` cookies
  (`Secure` outside plain-http Development): a 30-minute access token and a 7-day refresh token (path `/api/auth`)
  that rotates on every use. Page scripts never see a token; nothing about the session is stored in localStorage
  (only a "renewed at" timestamp, used to coordinate tabs — CR-015).
- Changes (POST/PUT/DELETE) made with the cookies must send the header `X-Requested-With: RahatCare` (CSRF protection);
  the frontend's `api()` helper does this. Swagger and other tools may use `Authorization: Bearer <token>` instead.
- On a 401 the app renews the session once with `POST /api/auth/refresh`, then sends the user to the login page.
- Reusing an old refresh token is treated as theft and ends all of the user's sessions — except when two tabs renew
  at the same moment (`Jwt:RefreshReuseGraceSeconds`, default 30 s; CR-015). Within that window the server can't tell
  which holder is genuine, in either direction:
  - the real user renewed first and a thief replays the old token → the thief gets one short-lived access token, never
    a refresh token;
  - a thief renewed first and the real user's tab presents the old token → the user is let through; when the user
    logs out, every token renewed from the one they present is revoked too, ending the thief's session. If the thief
    renews again, the old token no longer gets the grace and all sessions end (theft detection).
  Set `Jwt:RefreshReuseGraceSeconds` to `0` to turn the window off.
- Revoking a caregiver ends their login immediately (CR-011): their tokens stop working at the next request.
- The token signing key `Jwt:Key` (32+ characters) has a dev-only value in `appsettings.Development.json`; everywhere
  else it must come from an environment variable (`Jwt__Key`) or user-secrets, never from git.
- Login/register are rate-limited per client IP; behind a proxy see "Client IP behind a proxy" in `docs/DEPLOY.md`.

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
  On **PostgreSQL** (production, CR-043) apply the idempotent script from `docs/DEPLOY.md`, section
  "PostgreSQL (production, CR-043)" — the SQLite bundle below is for SQLite only.
- **Changing the model:** add a migration for **both** databases (CR-043: SQLite and PostgreSQL keep separate sets):
  ```bash
  cd backend
  dotnet ef migrations add <Name> --project ElderCare.Api --context AppDbContext --output-dir Data/Migrations
  dotnet ef migrations add <Name> --project ElderCare.Api --context PostgresDbContext --output-dir Data/Migrations/Postgres
  dotnet ef migrations has-pending-model-changes --project ElderCare.Api --context AppDbContext       # no changes
  dotnet ef migrations has-pending-model-changes --project ElderCare.Api --context PostgresDbContext  # no changes
  ```
  Commit the generated files. `dotnet test` also fails if the model and the latest migration of either set don't match.
  Data steps written as raw SQL must work on both (e.g. `TRUE`/`FALSE` for booleans, double-quoted names).

**Applying migrations in a release.** Take a backup of the database first. SQLite runs in WAL mode (CR-040), so copy it
with `sqlite3 rahatcare.db "VACUUM INTO 'backup.db'"` (or `.backup`), not by copying the `.db` file alone — see
`docs/DEPLOY.md`.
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
