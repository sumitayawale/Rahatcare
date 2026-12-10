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
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk if not fixed: **High (BLOCKER)** · Effort: S
- Why: Registering with `"role": 99` currently gives admin-level read access to every booking (elder names, phones, addresses).
- Scope: `AuthController.Register`, `BookingService.ForUserAsync`, JSON enum options, + tests.
- Acceptance: only Elder/Caregiver can self-register; unknown roles get 403 everywhere; test covers it.

### CR-002 — Protect elder data from caregivers who haven't accepted the job
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk if not fixed: **High (BLOCKER)** · Effort: M
- Why: Any self-registered (unverified) caregiver can list open jobs with the elder's phone, full address and health notes.
- Scope: `/bookings/open` requires verified caregivers; open jobs show only service, time and area; contact details only to the assigned caregiver while Accepted/InProgress; clear the caregiver from cancelled bookings.

### CR-003 — Stop two caregivers accepting the same booking
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk: Medium (MAJOR) · Effort: S
- Scope: atomic conditional update on accept/start/complete/cancel/release; 409 "already accepted"; concurrency test.

### CR-004 — Revoking a caregiver removes their jobs
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk: Medium (MAJOR) · Effort: S
- Scope: on revoke, return their Accepted bookings to Requested; `IsVerified` checked on every caregiver action.

### CR-005 — Visits can only be started near the scheduled time
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk: Low · Effort: S

### CR-006 — Correct UTC handling for booking times; max 90 days ahead
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk: Low · Effort: S

### CR-007 — Login rate limiting and stronger passwords
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk: Low now, required before production · Effort: S

### CR-008 — Accessibility fixes for elders (rating stars, badge size, booking form close behaviour, "Go back" label)
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk: Low · Effort: S

### CR-009 — Move login token out of browser storage (httpOnly cookies + refresh tokens)
- Status: **Done** — approved by Sumit 10 Dec 2026, reviewer APPROVE, merged 10 Dec 2026 · Risk if not fixed: Medium (any XSS could steal a 12-hour token) · Effort: M
- Why: Follow-up to CR-007 finding; a stolen token would expose elders' personal data.
- Scope: auth cookies (httpOnly, Secure, SameSite=Strict), short-lived access token + rotating refresh token stored hashed, logout revokes, frontend stops using localStorage for the token, CSRF protection, tests.

---
## Proposed follow-ups from the developer's CR-001…CR-009 hand-off (10 Dec 2026), waiting for Sumit

### CR-010 — Database migrations instead of EnsureCreated
- Status: **Approved by Sumit on 10 Dec 2026** → In progress · Risk: Medium (needed before any real data) · Effort: S
- Why: Today a schema change means deleting the database. Real user data must survive upgrades.

### CR-011 — Revoking a caregiver ends their login immediately
- Status: Proposed · Risk: Low · Effort: S
- Why: Revoked caregivers keep their login for up to 30 min (they can't act on jobs). Revoke their refresh tokens and check account status on each request.

### CR-012 — Login limits work behind a load balancer
- Status: Proposed · Risk: Low now, required before production · Effort: S
- Why: Behind a proxy, all users would share one limit. Configure forwarded headers for trusted proxies.

### CR-013 — Structured city/locality field on addresses
- Status: **Approved by Sumit on 10 Dec 2026** → In progress · Risk: Medium (privacy) · Effort: M
- Why: The "area" shown to caregivers is taken from free text; "…, Flat 4B" would leak. Store city/locality separately.

### CR-014 — Show times in the elder's time zone (IST) in API messages
- Status: Proposed · Risk: Low · Effort: S

### CR-015 — Multiple browser tabs should not log the user out on refresh
- Status: Proposed · Risk: Low · Effort: S

### CR-016 — Show caregiver name on the elder's cancelled bookings
- Status: Proposed · Risk: Low · Effort: S

### CR-017 — Housekeeping: update README/docs for cookie login, update test SDK package, validate enum query strings
- Status: Proposed · Risk: Low · Effort: S

---
## Decisions on the reviewer's CR-001…CR-009 findings — approved by Sumit on 10 Dec 2026
1. CR-002: remove the elder's first name from open jobs (open jobs = service, time, area only).
2. CR-009: test-only dependency `Microsoft.AspNetCore.Mvc.Testing` 8.0.11 approved.
3. CR-004: close the revoke/accept race — verification checked inside the atomic update (accept, and start/complete).
4. CR-003: the atomic update on the rating step is accepted as part of CR-003.
