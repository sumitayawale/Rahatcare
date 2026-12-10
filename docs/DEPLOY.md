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
| `Jwt__Key` | **yes** | 32+ random characters | Secret. Generate with `openssl rand -base64 48`. Never commit it. |
| `ConnectionStrings__Default` | no | `Data Source=/data/rahatcare.db` | SQLite file path (default in the image). |
| `Database__MigrateOnStartup` | no | `false` (image default) | `true` applies migrations at startup. OK for the demo; see "Migrations". |
| `Demo__Enabled` | no | `false` | `true` seeds demo elder/caregiver accounts (India + UAE, password `Demo@123`) and shows demo-login buttons and a "Demo version" banner. The approved service catalogue is always present (it comes from a migration). |
| `Demo__AdminPassword` | no (secret) | strong random password | Demo mode only: creates `admin@rahatcare.demo` with this password. Not set → no demo admin is created (a warning is logged). There is no one-tap admin button. |
| `Cors__Origins__0` | no | `http://localhost:5173` | Only needed if the frontend is served from another origin (not the case in the container). |
| `RateLimiting__Auth__PermitLimit` | no | `10` | Login/register attempts per minute per client IP. |
| `Jwt__AccessTokenMinutes` / `Jwt__RefreshTokenDays` | no | `30` / `7` | Session lifetimes. |

The container listens on port **8080** and has a health check on `GET /api/health`.

> **Rate limiting behind a proxy:** login/register limits are per client IP. Behind Azure's front end (or any reverse
> proxy) the app currently sees the proxy's address, so all visitors may share one limit. Trusting forwarded IP headers
> safely is **CR-012 (not yet approved)**; until then, if demo visitors hit "Too many attempts", raise
> `RateLimiting__Auth__PermitLimit` for the demo instead.

## Run locally with Docker

```bash
docker build -t rahatcare .
docker run --rm -p 8080:8080 \
  -e Jwt__Key="$(openssl rand -base64 48)" \
  -e Demo__Enabled=true \
  -e Database__MigrateOnStartup=true \
  -e Demo__AdminPassword="$(openssl rand -base64 18)" \
  -v rahatcare-data:/data \
  rahatcare
# open http://localhost:8080  (demo elder/caregiver password: Demo@123; the admin password is the one you passed in)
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

**Updating the demo:** `az acr build -r rahatcaredemoacr -t rahatcare:demo .` then
`az webapp restart -g rg-rahatcare-demo -n rahatcare-demo`.

**Removing everything:** `az group delete -n rg-rahatcare-demo`.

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
  After moving to SQL Server / PostgreSQL, use `dotnet ef migrations script --idempotent` instead (see README).

## Checklist before sharing the link
- [ ] Sumit approved this deployment.
- [ ] `Demo__Enabled=true` and the "Demo version" banner shows; no real personal data loaded.
- [ ] `Jwt__Key` is random and not reused anywhere else.
- [ ] HTTPS only; `/api/health` returns `{"status":"ok"}`.
- [ ] `Demo__AdminPassword` is a strong password known only to the demo team (or not set, if no admin is needed).
