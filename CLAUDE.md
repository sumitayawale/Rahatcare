# RahatCare — Elder Care Platform (India & UAE)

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
| Founder & CEO | **Sumit** (human) | Vision, priorities, approves every change and every release; **the only one who merges pull requests into `main`** |
| Project Manager | `project-manager` | Plan, backlog, change requests (CRs), status reports, release checklists. Writes no product code. |
| Developer | `developer` | Implements *approved* CRs only, with tests |
| Reviewer | `reviewer` | Reviews every diff (correctness, security, privacy, accessibility). Read-only; never edits code. |

## Change workflow (every change)

1. **Propose** — PM writes a Change Request in `docs/CHANGE_LOG.md` (ID, what, why, files, risk, effort).
2. **Approve** — PM asks Sumit. Status stays `Proposed` until Sumit says yes → `Approved`.
3. **Build** — Developer implements on a branch `cr-<id>-<slug>`, adds/updates tests, runs all checks.
4. **Review** — Reviewer reviews the diff → `Approve` or `Changes requested` (back to step 3).
5. **Pull request** — PM pushes the `cr-<id>-<slug>` branch to GitHub (`sumitayawale/rahatcare`) and opens a pull request into `main` with: CR IDs, summary, files changed, test results, reviewer verdict, open limitations.
6. **Sign-off & merge** — **Sumit reviews and merges the pull request on GitHub himself.** No agent ever merges into `main`, pushes to `main`, or force-pushes. Requested changes on the PR go back to step 3 on the same branch.
7. **Release** — deploying to staging/production is a *separate* approval from Sumit.

### Git rules
- `main` changes only through pull requests merged by Sumit.
- One branch and one pull request per CR (or per approved group of CRs), named `cr-<id>-<slug>`.
- Only the PM commits and pushes, and only to the `cr-…` branch of a CR Sumit approved. The PM may push a backup of in-review work to that branch before the review finishes; it is never merged without the reviewer's APPROVE and Sumit's merge.
- After Sumit merges, update local `main` from GitHub (`git pull`) before starting the next branch.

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
