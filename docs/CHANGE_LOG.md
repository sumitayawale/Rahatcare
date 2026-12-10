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

---
## Proposed by the reviewer's MVP audit (10 Dec 2026), waiting for Sumit

### CR-001 — Block undefined roles at sign-up
- Status: **Approved by Sumit on 10 Dec 2026** → In progress · Risk if not fixed: **High (BLOCKER)** · Effort: S
- Why: Registering with `"role": 99` currently gives admin-level read access to every booking (elder names, phones, addresses).
- Scope: `AuthController.Register`, `BookingService.ForUserAsync`, JSON enum options, + tests.
- Acceptance: only Elder/Caregiver can self-register; unknown roles get 403 everywhere; test covers it.

### CR-002 — Protect elder data from caregivers who haven't accepted the job
- Status: **Approved by Sumit on 10 Dec 2026** → In progress · Risk if not fixed: **High (BLOCKER)** · Effort: M
- Why: Any self-registered (unverified) caregiver can list open jobs with the elder's phone, full address and health notes.
- Scope: `/bookings/open` requires verified caregivers; open jobs show only service, time and area; contact details only to the assigned caregiver while Accepted/InProgress; clear the caregiver from cancelled bookings.

### CR-003 — Stop two caregivers accepting the same booking
- Status: Proposed · Risk: Medium (MAJOR) · Effort: S
- Scope: atomic conditional update on accept/start/complete/cancel/release; 409 "already accepted"; concurrency test.

### CR-004 — Revoking a caregiver removes their jobs
- Status: Proposed · Risk: Medium (MAJOR) · Effort: S
- Scope: on revoke, return their Accepted bookings to Requested; `IsVerified` checked on every caregiver action.

### CR-005 — Visits can only be started near the scheduled time
- Status: Proposed · Risk: Low · Effort: S

### CR-006 — Correct UTC handling for booking times; max 90 days ahead
- Status: Proposed · Risk: Low · Effort: S

### CR-007 — Login rate limiting and stronger passwords
- Status: Proposed · Risk: Low now, required before production · Effort: S

### CR-008 — Accessibility fixes for elders (rating stars, badge size, booking form close behaviour, "Go back" label)
- Status: Proposed · Risk: Low · Effort: S
