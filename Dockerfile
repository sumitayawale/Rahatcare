# CR-020: one deployable for the shareable demo. The API serves the built React app from wwwroot (single origin).
#   docker build -t rahatcare .
#   docker run --rm -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Demo -e Jwt__Key="$(openssl rand -base64 48)" -e Demo__Enabled=true \
#     -e Database__MigrateOnStartup=true -v rahatcare-data:/data rahatcare
#   (add -e Demo__AdminPassword=<strong password> if you need the demo admin account; see docs/DEPLOY.md)
# Secrets come only from environment variables; nothing secret is baked into the image.

# ---- 1. Frontend build -------------------------------------------------------
FROM node:20-bookworm-slim AS web
WORKDIR /src/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# ---- 2. API publish ----------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS api
WORKDIR /src/backend
COPY backend/ElderCare.Api/ElderCare.Api.csproj ElderCare.Api/
RUN dotnet restore ElderCare.Api/ElderCare.Api.csproj
COPY backend/ElderCare.Api/ ElderCare.Api/
RUN dotnet publish ElderCare.Api/ElderCare.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# ---- 3. Runtime --------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
# curl is only used by the container health check below.
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/* \
 && mkdir -p /data && chown "$APP_UID" /data
WORKDIR /app
COPY --from=api /app ./
COPY --from=web /src/frontend/dist ./wwwroot

# Non-secret defaults; override with -e / App Service "Application settings".
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    ConnectionStrings__Default="Data Source=/data/rahatcare.db" \
    Database__MigrateOnStartup=false \
    Demo__Enabled=false
# Jwt__Key is required at runtime (the app refuses to start without a 32+ character random key).
# CR-044: Production refuses Demo__Enabled=true; a hosted demo sets ASPNETCORE_ENVIRONMENT=Demo.
# First admin of a real deployment: docker run --rm -e FirstAdmin__Email=… -e FirstAdmin__Password=… <db settings> rahatcare --create-admin

# SQLite lives on a mounted volume so data survives container restarts / redeploys.
VOLUME ["/data"]
EXPOSE 8080
USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD curl -fsS http://localhost:8080/api/health || exit 1

ENTRYPOINT ["dotnet", "ElderCare.Api.dll"]
