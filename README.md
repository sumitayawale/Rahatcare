# SahayCare — Elder care at home

Elders and families book verified caregivers for **Bathing**, **Nursing** and **Helping Hand** services, with one-tap **SOS**.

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

Demo accounts (Development only, password `Demo@123`): `elder@eldercare.demo`, `caregiver@eldercare.demo`, `admin@eldercare.demo`.

## Screenshots
See `docs/screenshots/`.
