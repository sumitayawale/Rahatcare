#!/usr/bin/env bash
# CR-025: run the RahatCare demo on ONE port — the API also serves the built React app (CR-020 SPA hosting),
# so the browser talks to a single origin (login cookies and the CSRF header just work, no Vite dev server needed).
#
#   bash scripts/demo.sh            # http://localhost:5080
#   PORT=5199 bash scripts/demo.sh  # another port
#
# Runs in the Demo environment (CR-044: production-like — no Swagger, no developer error pages, security headers —
# but demo mode allowed) with every demo setting given explicitly below.
# Each start: fresh demo database, fresh random token-signing key, and a fresh admin password (or the Codespaces
# secret DEMO_ADMIN_PASSWORD), printed in this terminal only. Demo only — never use it for real personal data.
set -euo pipefail

PORT="${PORT:-5080}"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
API="$ROOT/backend/ElderCare.Api"
DATA_DIR="$ROOT/.demo"           # gitignored
DB="$DATA_DIR/rahatcare-demo.db"
PASSWORD_FILE="$DATA_DIR/admin-password.txt"

# Already running on this port (e.g. a second editor window attached)? Then there is nothing to do.
if curl -fsS "http://localhost:$PORT/api/health" >/dev/null 2>&1; then
  echo "RahatCare demo is already running on port $PORT."
  exit 0
fi

# Only one start at a time: a second start exits instead of deleting the files the first one is using.
# The lock is held until the API stops (it is inherited by the API process below).
mkdir -p "$DATA_DIR"
exec 9>"$DATA_DIR/lock"
if ! flock -n 9; then
  echo "RahatCare demo is already starting (or running) in another terminal; not starting a second copy."
  exit 0
fi

random_base64() { # $1 = bytes
  if command -v openssl >/dev/null 2>&1; then openssl rand -base64 "$1"
  else head -c "$1" /dev/urandom | base64; fi | tr -d '\n'
}

echo "==> Building the frontend"
cd "$ROOT/frontend"
if [ ! -d node_modules ]; then npm ci; fi
npm run build

echo "==> Copying the built app into the API (wwwroot, not committed)"
rm -rf "$API/wwwroot"
mkdir -p "$API/wwwroot"
cp -R "$ROOT/frontend/dist/." "$API/wwwroot/"

echo "==> Building the API"
# No shared build servers: they would outlive this script and keep the start lock open.
dotnet build "$API/ElderCare.Api.csproj" -c Release -nologo -v quiet -nodeReuse:false -p:UseSharedCompilation=false

echo "==> Fresh demo database"
rm -f "$DB" "$DB-shm" "$DB-wal"

# Admin password: the Codespaces secret DEMO_ADMIN_PASSWORD if set, else a new random one ("Demo-" + 16 hex digits).
# CR-026: no pipe into `head` here — under `set -o pipefail` the writer could die of SIGPIPE and stop the script.
random_hex8() { # 8 random bytes as 16 hex digits
  if command -v openssl >/dev/null 2>&1; then openssl rand -hex 8
  else od -An -N8 -tx1 /dev/urandom | tr -d ' \n'; fi
}
PASSWORD_WARNING=""
if [ -n "${DEMO_ADMIN_PASSWORD:-}" ]; then
  ADMIN_PASSWORD="$DEMO_ADMIN_PASSWORD"
  if [ "${#ADMIN_PASSWORD}" -lt 12 ]; then
    PASSWORD_WARNING="    WARNING: the DEMO_ADMIN_PASSWORD secret is shorter than 12 characters.
    Anyone who guesses it can use the admin pages. Please set a longer one."
  fi
else
  ADMIN_PASSWORD="Demo-$(random_hex8)"
fi
umask 077
printf '%s\n' "$ADMIN_PASSWORD" > "$PASSWORD_FILE"

# All demo settings explicitly. CR-044: the "Demo" environment behaves like Production (reads no
# appsettings.Development.json, same security checks) but allows demo mode; Production refuses it.
export ASPNETCORE_ENVIRONMENT=Demo
export ASPNETCORE_URLS="http://0.0.0.0:$PORT"
export ConnectionStrings__Default="Data Source=$DB"
export Database__MigrateOnStartup=true
export Demo__Enabled=true
export Demo__AdminPassword="$ADMIN_PASSWORD"
export Jwt__Key="$(random_base64 48)"   # new every start: old sessions end when the demo restarts
# Everyone reaches the demo through the same forwarding proxy, so allow more login attempts per minute (demo only).
export RateLimiting__Auth__PermitLimit="${DEMO_LOGIN_LIMIT:-60}"

cat <<BANNER

  +--------------------------------------------------------------------+
    RahatCare demo — port $PORT
    Demo users (elder / caregiver / family): password Demo@123
    Admin login: admin@rahatcare.demo / $ADMIN_PASSWORD
${PASSWORD_WARNING:+$PASSWORD_WARNING
}    (also saved in .demo/admin-password.txt; a new one each start
     unless the DEMO_ADMIN_PASSWORD Codespaces secret is set)
  +--------------------------------------------------------------------+

BANNER

echo "==> Starting RahatCare on port $PORT (Ctrl+C to stop)"
cd "$API"
# Run the built app directly (no build servers left behind holding the start lock); content root = this folder,
# so the app serves ./wwwroot.
exec dotnet "$API/bin/Release/net8.0/ElderCare.Api.dll"
