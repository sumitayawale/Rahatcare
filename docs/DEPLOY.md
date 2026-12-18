# Deploying RahatCare (shareable demo) — CR-020

> **Release approval:** deploying to any environment is a separate approval from Sumit (see `CLAUDE.md`).
> This guide prepares the steps; nothing has been deployed yet and no cloud account exists.
> The hosted demo must hold **demo data only** — no real personal or health data.

The app ships as **one container**: the ASP.NET Core API also serves the built React app, so the browser talks to a
single origin (this keeps the `SameSite=Strict` login cookies simple). SQLite stores the data in a file whose path comes
from configuration.

## Settings (environment variables)

| Setting | Required | Example / default | Notes |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | no | `Production` (image default) · `Demo` | CR-044: `Production` for real users (demo mode refused); `Demo` for a hosted demo with demo data only. See "Production safety (CR-044)". |
| `Jwt__Key` | **yes** | 32+ random characters | Secret. Generate with `openssl rand -base64 48`. Never commit it. Placeholder/development keys are refused outside Development. |
| `Database__Provider` | no | `Sqlite` (default) or `PostgreSQL` | CR-043: SQLite for the demo, Codespaces and tests; PostgreSQL for production. |
| `ConnectionStrings__Default` | no (SQLite) / **yes** (PostgreSQL) | `Data Source=/data/rahatcare.db` · `Host=db.example;Database=rahatcare;Username=rahatcare_app;Password=…;SSL Mode=Require` | SQLite file path (default in the image), or the PostgreSQL connection string — **a secret**: set it in the environment / secret store, never in git. The app refuses to start on PostgreSQL without it. |
| `Database__MigrateOnStartup` | no | `false` (image default) | `true` applies migrations at startup. OK for the demo; see "Migrations". |
| `Demo__Enabled` | no | `false` | Only allowed with `ASPNETCORE_ENVIRONMENT=Demo` (or Development); Production refuses to start with it. `true` seeds demo elder/caregiver accounts (India + UAE) and a Dubai family member with a mother in Pune on the care plan (all password `Demo@123`), and shows demo-login buttons and a "Demo version" banner. The approved service catalogue is always present (it comes from a migration). |
| `Demo__AdminPassword` | no (secret) | strong random password | Demo mode only: creates `admin@rahatcare.demo` with this password. Not set → no demo admin is created (a warning is logged). There is no one-tap admin button. |
| `Cors__Origins__0` | no | empty (no cross-origin access) | CR-044: not needed — the app and API share one origin (and Vite's dev server proxies `/api`). Only if another site must call the API: its `https://` origin; `*`, `http://` and localhost are refused outside Development. |
| `FirstAdmin__Email` / `FirstAdmin__Password` | only for `--create-admin` | — | CR-044: one-time first admin (see "First admin account"). The password is a secret; remove both after use. |
| `RateLimiting__Auth__PermitLimit` | no | `10` | Login/register attempts per minute per client IP. |
| `Jwt__AccessTokenMinutes` / `Jwt__RefreshTokenDays` | no | `30` / `7` | Session lifetimes. |
| `Jwt__RefreshReuseGraceSeconds` | no | `30` | Two browser tabs renewing the session at once within this many seconds is not treated as token theft (CR-015). `0` turns it off. |
| `Payouts__CaregiverSharePercent` | no | `75` | Caregiver's share of each visit's value (0–100), shown as their earnings. |

The container listens on port **8080** and has a health check on `GET /api/health`.

> **Rate limiting behind a proxy:** see "Client IP behind a proxy (CR-012)" below. Until a trusted proxy is configured,
> every visitor coming through the same proxy shares one login limit.

## Client IP behind a proxy (CR-012)

Login/register limits (`RateLimiting__Auth__*`) are counted **per client IP**. Behind a load balancer or Azure's front
end, the app's TCP peer is the proxy, and the visitor's real IP is only in the `X-Forwarded-For` header. The app reads
`X-Forwarded-For` and `X-Forwarded-Proto` **only from proxies you list**:

| Setting | Default | Notes |
|---|---|---|
| `ForwardedHeaders__KnownProxies__0`, `__1`, … | empty | Exact proxy IP addresses, e.g. `10.0.0.4`. |
| `ForwardedHeaders__KnownNetworks__0`, `__1`, … | empty | Proxy address ranges in CIDR form, e.g. `10.0.0.0/24`. |
| `ForwardedHeaders__ForwardLimit` | `1` | Proxy hops to read from the right of the header (1 = only the proxy directly in front of the app). |
| `Diagnostics__LogConnectionPeer` | `false` | Temporary setup aid: logs each request's connecting address (the proxy's, when behind a proxy). Turn off after use. |

- **Both lists empty (the default): the headers are ignored completely.** A visitor can't spoof a new IP with a fake
  `X-Forwarded-For`. In that case everyone behind one proxy shares one limit.
- Never trust everyone: `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` and `0.0.0.0/0` are refused at startup: anyone could
  then pick their own IP and bypass the login limit.
- A wrong entry (not an IP / not a CIDR) stops the app at startup with a clear message.
- The headers are applied first in the pipeline, so the rate limiter, login cookies (`Secure`) and logs all see the real
  client IP and scheme.

### Azure App Service

App Service's front end ends HTTPS and forwards the request to the container, adding `X-Forwarded-For` (client IP) and
`X-Forwarded-Proto`. **The front end's addresses are not fixed or documented as a stable list**, so we can't give an exact
range here. The safe procedure:

1. Deploy with the lists empty (safe default; everyone shares one limit — raise `RateLimiting__Auth__PermitLimit` for the
   demo if needed).
2. Find the address the front end connects from (**to confirm on the real Azure setup**). Our container has no SSH
   server or network tools, so the app has a temporary, opt-in diagnostic for this:
   - Set the app setting `Diagnostics__LogConnectionPeer=true` (default `false`) and make sure container logging is on
     (App Service → Monitoring → **App Service logs** → Application logging: File System).
   - Open **Log stream**, load the site a few times, and read lines like
     `Connection peer 10.x.x.x; X-Forwarded-For present: True`. The peer address is the front end's. Only that address and
     a yes/no for the header are logged — never the header's value or any other request data, so **when behind a proxy**
     the visitor's IP is not logged. If the container is ever reached directly (no proxy in front), the connecting
     address *is* the visitor's IP — another reason to keep the diagnostic on only briefly.
   - **Turn it off right after:** delete the `Diagnostics__LogConnectionPeer` setting (or set it to `false`); the app
     restarts with the diagnostic off. While it is on, the app logs a warning at startup as a reminder.
3. Set `ForwardedHeaders__KnownNetworks__0` to the **smallest private range** that covers those addresses (e.g. the
   `/24` or `/16` they belong to — never a public range), restart, and check that two different devices no longer share a
   limit. The app logs a startup warning if a trusted range is not private (10/8, 172.16/12, 192.168/16, fc00::/7,
   loopback), and refuses shortened addresses such as `10.0.0` (always write all four parts).
4. Re-check after platform changes (scale up/out, moving region): if the internal range changes, the app falls back to
   the safe behaviour (headers ignored), it never starts trusting strangers.

We expect that only App Service's front end can reach the container's port, so that trusting the private range it
connects from is safe; **confirm this with Microsoft's current App Service documentation** before relying on it. If
**Azure Front Door** is put in front later, the app must also only accept traffic from Front Door (App Service access
restrictions with the `AzureFrontDoor.Backend` service tag and the `X-Azure-FDID` header check), and `ForwardLimit` must
be raised to cover both hops; verify the exact setup against Microsoft's current documentation before relying on it.

### Rate limits are per instance

The limits are kept **in memory in each running instance**. The demo runs a **single instance**, so this is exact. If
the app is scaled out to several instances, each one counts separately (a visitor could get up to N × the limit), and a
restart resets the counts. A shared store (e.g. Redis) would be needed for exact limits across instances — a separate
change.

## Run locally with Docker

```bash
docker build -t rahatcare .
docker run --rm -p 8080:8080 \
  -e ASPNETCORE_ENVIRONMENT=Demo \
  -e Jwt__Key="$(openssl rand -base64 48)" \
  -e Demo__Enabled=true \
  -e Database__MigrateOnStartup=true \
  -e Demo__AdminPassword="$(openssl rand -base64 18)" \
  -v rahatcare-data:/data \
  rahatcare
# open http://localhost:8080  (demo elder/caregiver/family password: Demo@123; the admin password is the one you passed in)
```

Notes:
- Outside Development the login cookies are `Secure`. Browsers accept `Secure` cookies on `http://localhost`, but not
  on other plain-http hosts, so use HTTPS for anything that isn't localhost.
- Delete the volume (`docker volume rm rahatcare-data`) to start from fresh demo data.

## Azure App Service (Linux, B1) with the container

Approximate cost (check the Azure pricing calculator for your region before approving):
- App Service plan **B1 Linux**: about **US$13 / month** (≈ ₹1,100 / AED 48). Billed while the plan exists, even if stopped.
- Container registry: **Azure Container Registry Basic** about **US$5 / month**, or use GitHub Container Registry (free
  for this size) instead.
- Total for the demo: roughly **US$13–18 / month**. Delete the resource group when the demo is over to stop all charges.

Steps (Azure CLI; names are examples):

```bash
# 0. One-time
az login
az group create -n rg-rahatcare-demo -l centralindia            # or uaenorth

# 1. Registry + image
az acr create -g rg-rahatcare-demo -n rahatcaredemoacr --sku Basic
az acr build -r rahatcaredemoacr -t rahatcare:demo .             # builds the Dockerfile in Azure

# 2. Plan + web app
az appservice plan create -g rg-rahatcare-demo -n plan-rahatcare-demo --is-linux --sku B1
az webapp create -g rg-rahatcare-demo -p plan-rahatcare-demo -n rahatcare-demo \
  --deployment-container-image-name rahatcaredemoacr.azurecr.io/rahatcare:demo
az webapp identity assign -g rg-rahatcare-demo -n rahatcare-demo
#   allow the app to pull from the registry (managed identity, no registry password):
az role assignment create --assignee "$(az webapp identity show -g rg-rahatcare-demo -n rahatcare-demo --query principalId -o tsv)" \
  --role AcrPull --scope "$(az acr show -n rahatcaredemoacr --query id -o tsv)"
az webapp config set -g rg-rahatcare-demo -n rahatcare-demo --generic-configurations '{"acrUseManagedIdentityCreds": true}'

# 3. Settings (Jwt__Key and Demo__AdminPassword are secrets: for anything beyond a demo, keep it in Key Vault and use a Key Vault reference)
az webapp config appsettings set -g rg-rahatcare-demo -n rahatcare-demo --settings \
  WEBSITES_PORT=8080 \
  ASPNETCORE_ENVIRONMENT=Demo \
  Jwt__Key="$(openssl rand -base64 48)" \
  Demo__Enabled=true \
  Database__MigrateOnStartup=true \
  Demo__AdminPassword="<strong password, share only with the people running the demo>" \
  WEBSITES_ENABLE_APP_SERVICE_STORAGE=false

# 4. HTTPS only + health check
az webapp update -g rg-rahatcare-demo -n rahatcare-demo --https-only true
az webapp config set -g rg-rahatcare-demo -n rahatcare-demo --health-check-path /api/health
```

Open `https://rahatcare-demo.azurewebsites.net` and log in with a demo account.

**Where the data lives.** With the settings above the SQLite file is inside the container (`/data`). That is the
recommended setup for the demo: every restart or redeploy starts again from fresh demo data, and SQLite stays on a local
disk. Anything visitors created (new accounts, bookings) is lost on restart — fine for a demo, not for real users.
Putting SQLite on App Service's shared `/home` storage would survive restarts, but that storage is a network share where
SQLite file locking is unreliable and the non-root container user may not be able to write; don't use it. For real data,
move to a managed database (e.g. Azure SQL / PostgreSQL) first — that needs its own CR.

**SQLite runs in WAL mode (CR-040).** At startup the app switches the database to SQLite's write-ahead log
(`PRAGMA journal_mode=WAL`, stored in the file) and gives every connection a 15-second busy timeout, so requests that
write at the same moment (e.g. several browser tabs renewing the login) wait for each other instead of failing with
"database is locked". Next to `rahatcare.db` you will see `rahatcare.db-wal` and `rahatcare.db-shm`; they belong to the
database — never delete only one of them while the app runs, and delete all three together when resetting a demo
(`scripts/demo.sh` does this).
- **Local disks only.** WAL needs shared memory between connections and is fine on a local disk (the container's `/data`
  volume, Codespaces, a laptop). It is **unsafe on network file systems** — Azure Files, App Service's `/home` share,
  SMB/NFS mounts — which is one more reason never to put the SQLite file there.
- **Backups must include the WAL.** Copying only `rahatcare.db` can miss the most recent changes, which may still be in
  `rahatcare.db-wal`. Take a consistent copy while the app runs with either:
  ```bash
  sqlite3 /data/rahatcare.db "VACUUM INTO '/backup/rahatcare-$(date +%F).db'"   # a compact, self-contained copy
  sqlite3 /data/rahatcare.db ".backup '/backup/rahatcare-$(date +%F).db'"       # SQLite's online backup API
  ```
  (or stop the app and copy all three files together).
- **One instance only.** SQLite (WAL or not) is for a single app instance. Running several instances needs PostgreSQL
  (planned, see `docs/PLAN.md`).

**Updating the demo:** `az acr build -r rahatcaredemoacr -t rahatcare:demo .` then
`az webapp restart -g rg-rahatcare-demo -n rahatcare-demo`.

**Removing everything:** `az group delete -n rg-rahatcare-demo`.

## PostgreSQL (production, CR-043)

Set `Database__Provider=PostgreSQL` and `ConnectionStrings__Default` (from the platform's secret store, e.g. App Service
"Connection strings" or Key Vault). Everything else is the same image.
- **Database and user:** create an empty database and a login role that owns it (it needs to create tables when the
  migrations run). Use TLS (`SSL Mode=Require`) to a managed server (e.g. Azure Database for PostgreSQL Flexible Server).
- **Migrations:** PostgreSQL has its own migrations (`Data/Migrations/Postgres`, context `PostgresDbContext`). Apply them
  as a release step, after a backup, with an idempotent script or a bundle:
  ```bash
  cd backend && dotnet tool restore
  dotnet ef migrations script --idempotent --project ElderCare.Api --context PostgresDbContext -o migrate-postgres.sql
  psql "$DATABASE_URL" -v ON_ERROR_STOP=1 -f migrate-postgres.sql
  ```
  A new database also gets the service catalogue and the care plan from these migrations (as with SQLite).
- **Backups:** use the managed server's automatic backups (point-in-time restore) and, before each release, a
  `pg_dump --format=custom "$DATABASE_URL" -f rahatcare-$(date +%F).dump`.
- **Several instances:** PostgreSQL is what makes more than one app instance possible. Note that login rate limits
  are still counted per instance (see "Rate limits are per instance").
- **Logs:** SQL is logged without parameter values (EF Core's sensitive-data logging stays off), so no personal data
  reaches the logs.
- **Data from the SQLite demo is not copied** — the demo only ever holds demo data.
- **Never run Development mode against a production database.** `appsettings.Development.json` sets
  `Database:MigrateOnStartup=true` (and turns on demo mode), so a Development instance would change the production
  schema on start and add demo accounts. Production runs with `ASPNETCORE_ENVIRONMENT=Production` (the image default)
  and `Database__MigrateOnStartup=false`; migrations are only applied with the reviewed script above.
- **The SQLite default in `appsettings.json` is never used for PostgreSQL**: with `Database__Provider=PostgreSQL` the app
  refuses to start unless `ConnectionStrings__Default` is a real PostgreSQL connection string (it names a `Host=`).

## Production safety (CR-044)

**Environments.** `Development` and `Testing` (a laptop, Codespaces, the automated tests) are not checked. Every other
environment is treated as a hosted site:
- `Demo` (`scripts/demo.sh`, the Azure demo): demo mode allowed, demo data only.
- `Production` (the image default, and any other name such as `Staging`): real users.

**The app refuses to start** (and the log lists every reason) when, outside Development/Testing:
- `Demo__Enabled=true` and the environment is not `Demo` — demo accounts with a published password must never exist
  next to real data;
- `Jwt__Key` is shorter than 32 characters, is a placeholder (contains e.g. `dev-only`, `change-me`, `example`) or is too
  simple — generate one with `openssl rand -base64 48`;
- a `Cors__Origins__*` entry is `*`, `http://…`, localhost or not a bare origin;
- `Demo__Enabled=true` with `Database__Provider=PostgreSQL` (in any hosted environment, Demo included): PostgreSQL is the
  production database and never gets demo accounts. A hosted demo uses SQLite;
- the database holds the accounts the demo seed creates (`elder@rahatcare.demo` and the others) and the environment is
  not `Demo`. Outside Development, Testing and Demo, sign-up refuses every `@rahatcare.demo` address ("That email
  address is not allowed."), so visitors can't create look-alike accounts; the check looks only for the seeded accounts.

**No demo data in Production.** Demo users are only created in Development, Testing and Demo. **A database that has
ever held demo data must never be reused for Production** — not even after deleting the demo accounts: always start
Production on a fresh, empty database. The app refuses to start in Production on a database with demo accounts, and
`--create-admin` refuses it too. A real database starts
with no accounts at all (the service catalogue and care plan come from the migrations); the first admin is created as
below, and staff/caregiver accounts from there.

### First admin account

There is **no web page or API call that creates an admin**. Run the image once with the `--create-admin` command, with
the same database settings as the website (PostgreSQL connection string, migrations already applied) and the account
details in **environment variables** (never on the command line, which ends up in shell history):

```bash
read -r -p "Admin email: " FA_EMAIL; read -r -s -p "Admin password: " FA_PASSWORD; echo
docker run --rm \
  -e Database__Provider=PostgreSQL -e ConnectionStrings__Default="$DATABASE_URL" \
  -e FirstAdmin__Email="$FA_EMAIL" -e FirstAdmin__Password="$FA_PASSWORD" \
  -e FirstAdmin__FullName="Sumit" \
  rahatcare --create-admin
unset FA_EMAIL FA_PASSWORD
```

(Without Docker: `FirstAdmin__Email=… FirstAdmin__Password=… dotnet ElderCare.Api.dll --create-admin`.)
- It creates the account, prints one line and exits (code 0); the website is not started. It never prints or logs the
  password. Exit code 1 with a plain message means nothing was changed.
- **Refuses if an admin already exists**, so it can't be used later to slip in a second admin. To add another admin on
  purpose, set `FirstAdmin__AllowAdditional=true` for that one run. It also refuses an email that already has an
  account, demo (`@rahatcare.demo`) addresses, and any database that holds demo accounts (use a fresh database).
  The check and the insert are one serializable transaction, so runs started at the same moment create exactly one admin
  (on PostgreSQL the others retry and then refuse; EF Core's error logging for those retried attempts is switched off
  for this command, so its output is only its own result line).
- **Password rule:** at least 14 characters (at most 72 bytes), at least three of lower-case / capitals / numbers /
  symbols, not containing the email name, "rahatcare" or "password". A password manager's generated password is ideal.
- The database must be reachable from where you run it (e.g. allow your IP on the Azure PostgreSQL firewall for the
  run, then remove the rule). Remove the variables afterwards and log in on the website.

### Security headers

Every response (pages, API, files, errors) carries:

| Header | Value | Why |
|---|---|---|
| `Content-Security-Policy` | `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' blob: data:; font-src 'self'; connect-src 'self'; media-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'` | Only our own scripts and styles run (no inline scripts: the early display-preference script is `/display-prefs.js`); arrival-photo previews use `blob:` URLs. |
| `Strict-Transport-Security` | `max-age=31536000` | Hosted environments only (not Development/Testing, not localhost). Subdomains are not included; add `includeSubDomains`/preload only once the whole domain is HTTPS-only (needs Sumit's decision). |
| `X-Content-Type-Options` | `nosniff` | |
| `X-Frame-Options` | `DENY` | With `frame-ancestors 'none'`: the app can't be put inside another site's frame. |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | Other sites (e.g. WhatsApp links) see only our domain, never the page address. |
| `Permissions-Policy` | `geolocation=(self), camera=(self), microphone=(), …` | Location for the caregiver's arrival check-in and the camera for the arrival selfie; everything else off. |

Swagger UI (Development only) is served without the CSP, because it needs inline scripts. If a future change adds a
third-party script, font or analytics, the CSP must be extended in `Services/SecurityHeaders.cs` (a separate CR).

### Errors and logs

- An unexpected error returns a plain-language message and a **reference** (the request id) — JSON for API calls,
  a small page for page loads — never the exception text or a stack trace. Every API error (`application/problem+json`)
  also has `requestId`. The log line `Request <id> failed with <error type>` next to ASP.NET Core's error entry lets
  support find it.
- Logs hold no personal data: SQL statements are not logged (`Microsoft.EntityFrameworkCore.Database.Command` at
  `Warning`, and never with parameter values), request logs are off (`Microsoft.AspNetCore` at `Warning`), and the
  app's own log lines contain counts, types and ids only.

### Behind Azure's front end

Configure the trusted proxy as in "Client IP behind a proxy (CR-012)". Until it is set, the app logs a startup warning,
all visitors share one login limit, and the app sees plain HTTP (HSTS is still sent; cookies are always `Secure`
outside Development). Keep App Service's **HTTPS only** on; the app does not redirect HTTP itself.

## Migrations

- **Demo:** `Database__MigrateOnStartup=true` applies pending migrations when the container starts. Acceptable because
  the demo holds only demo data and runs a single instance.
- **Real production (later):** keep `Database__MigrateOnStartup=false` (the image default). The app then refuses to
  start, with a clear log message, while migrations are pending. Apply them as an approved release step, after a backup,
  with a migrations bundle (EF Core can't create idempotent SQL scripts for SQLite):
  ```bash
  cd backend && dotnet tool restore
  dotnet ef migrations bundle --project ElderCare.Api -o efbundle --force
  ./efbundle --connection "Data Source=/path/to/rahatcare.db"
  ```
  On PostgreSQL use `dotnet ef migrations script --idempotent --context PostgresDbContext` instead (see "PostgreSQL" above).

## Checklist before sharing the link
- [ ] Sumit approved this deployment.
- [ ] Demo: `ASPNETCORE_ENVIRONMENT=Demo`, `Demo__Enabled=true` and the "Demo version" banner shows; no real personal data loaded.
- [ ] Production: `ASPNETCORE_ENVIRONMENT=Production`, `Demo__Enabled` not set; first admin created with `--create-admin`
      and the `FirstAdmin__*` variables removed; trusted proxy set (no startup warning about it).
- [ ] `Jwt__Key` is random and not reused anywhere else.
- [ ] HTTPS only; `/api/health` returns `{"status":"ok"}`.
- [ ] `Demo__AdminPassword` is a strong password known only to the demo team (or not set, if no admin is needed).
