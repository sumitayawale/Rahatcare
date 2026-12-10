# SahayCare (working name) — Elder Care Platform

Elders and their families book verified caregivers for **Bathing**, **Nursing** and **Helping Hand** services, all in one app.
Stack: **ASP.NET Core 8 Web API** (`backend/`) + **React 19 / Vite** (`frontend/`).

## Governance — READ FIRST (non-negotiable)

- **Sumit is the Founder & CEO and the only approver.** No agent may make *any* change without Sumit's explicit permission.
- "Change" means: editing/creating/deleting code or docs, adding dependencies, DB schema changes, commits, pushes, merges, deployments, config/secret changes, or anything user-facing.
- Read-only work (reading code, running tests, reviewing, planning, estimating) does **not** need approval.
- Every change follows the gated workflow below. If unsure whether something counts as a change, **ask Sumit**.
- Approval must be explicit (e.g. "Approved", "Go ahead with CR-012"). Silence, or approval of a *different* change, is not approval.
- Approval covers only the scope that was described. Scope grows → ask again.

## Team (agents in `.claude/agents/`)

| Role | Agent | Responsibility |
|---|---|---|
| Founder & CEO | **Sumit** (human) | Vision, priorities, approves every change and every release |
| Project Manager | `project-manager` | Plan, backlog, change requests (CRs), status reports, release checklists. Writes no product code. |
| Developer | `developer` | Implements *approved* CRs only, with tests |
| Reviewer | `reviewer` | Reviews every diff (correctness, security, privacy, accessibility). Read-only; never edits code. |

## Change workflow (every change)

1. **Propose** — PM writes a Change Request in `docs/CHANGE_LOG.md` (ID, what, why, files, risk, effort).
2. **Approve** — PM asks Sumit. Status stays `Proposed` until Sumit says yes → `Approved`.
3. **Build** — Developer implements on a branch `cr-<id>-<slug>`, adds/updates tests, runs all checks.
4. **Review** — Reviewer reviews the diff → `Approve` or `Changes requested` (back to step 3).
5. **Sign-off** — PM shows Sumit the summary + review result. Only with Sumit's OK is it merged.
6. **Release** — deploying to staging/production is a *separate* approval from Sumit.

## Commands

```bash
# Backend (http://localhost:5080, Swagger at /swagger)
cd backend && dotnet test && cd ElderCare.Api && dotnet run --launch-profile http
# Frontend (http://localhost:5173, proxies /api to the backend)
cd frontend && npm install && npm run dev
```

## Engineering rules

- Business rules live in `backend/ElderCare.Api/Services` and are unit tested (`backend/ElderCare.Tests`).
- Every endpoint is role-protected (`Elder`, `Caregiver`, `Admin`). Never trust client-supplied user IDs; use the JWT.
- Elder health and address data is sensitive personal data: never log it, never put it in URLs, never send it to third parties without Sumit's approval.
- UI is for elderly users: min 18px text, 48px touch targets, high contrast, plain language, confirm destructive actions.
- No secrets in git. `Jwt:Key` comes from user-secrets / environment variables outside Development.
