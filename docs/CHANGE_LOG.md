# Change Requests

Every change needs **Sumit's explicit approval** before work starts (see `CLAUDE.md`).
Statuses: `Proposed` → `Approved` → `In progress` → `In review` → `Done` (or `Rejected`).

## Template
```
### CR-XXX — <title>
- Status: Proposed
- Why: <user / business value>
- Scope: <areas / files>
- Acceptance criteria: <bullet list>
- Risk: Low / Medium / High — <why>
- Effort: S / M / L
- Approved by Sumit on: —
```

---

### CR-000 — Build the MVP demo app
- Status: **Done**
- Why: Have a working app to demo to experienced people (nurses, caregivers, agencies, families).
- Scope: whole repo — .NET 8 API, React frontend, tests, docs, agent setup.
- Acceptance criteria: elder can book bathing/nursing/helping-hand services; caregiver can accept and complete; admin can verify caregivers and see SOS; tests pass.
- Risk: Low (local demo only, no real data)
- Effort: L
- Approved by Sumit on: 10 Dec 2026 ("start today for building app")
