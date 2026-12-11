#!/usr/bin/env bash
# CR-025: run the RahatCare demo on ONE port — the API also serves the built React app (CR-020 SPA hosting),
# so the browser talks to a single origin (login cookies and the CSRF header just work, no Vite dev server needed).
#
#   bash scripts/demo.sh            # http://localhost:5080
#   PORT=5199 bash scripts/demo.sh  # another port
#
# Demo only: Development settings (demo users, dev admin password DevAdmin@123, dev-only JWT key), and a fresh
# demo database on every start. Never use this for real personal data.
set -euo pipefail

PORT="${PORT:-5080}"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
API="$ROOT/backend/ElderCare.Api"
DATA_DIR="$ROOT/.demo"
DB="$DATA_DIR/rahatcare-demo.db"

# Already running on this port (e.g. a second editor window attached)? Then there is nothing to do.
if curl -fsS "http://localhost:$PORT/api/health" >/dev/null 2>&1; then
  echo "RahatCare demo is already running on port $PORT."
  exit 0
fi

echo "==> Building the frontend"
cd "$ROOT/frontend"
if [ ! -d node_modules ]; then npm ci; fi
npm run build

echo "==> Copying the built app into the API (wwwroot, not committed)"
rm -rf "$API/wwwroot"
mkdir -p "$API/wwwroot"
cp -R "$ROOT/frontend/dist/." "$API/wwwroot/"

echo "==> Fresh demo database"
mkdir -p "$DATA_DIR"
rm -f "$DB" "$DB-shm" "$DB-wal"

echo "==> Starting RahatCare on port $PORT (Ctrl+C to stop)"
cd "$API"
# Development = demo users + dev admin password + migrations on start (appsettings.Development.json).
# Demo-only overrides go here as environment variables, never into committed production config:
#  - everyone reaches the app through the same forwarding proxy, so allow more login attempts per minute.
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS="http://0.0.0.0:$PORT"
export ConnectionStrings__Default="Data Source=$DB"
export Demo__Enabled=true
export Database__MigrateOnStartup=true
export RateLimiting__Auth__PermitLimit="${DEMO_LOGIN_LIMIT:-60}"
exec dotnet run --no-launch-profile
