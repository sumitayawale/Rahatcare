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
- Status: **Done** — approved by Sumit, reviewer APPROVE, merged 10 Dec 2026 · Risk: Medium (needed before any real data) · Effort: S
- Why: Today a schema change means deleting the database. Real user data must survive upgrades.

### CR-011 — Revoking a caregiver ends their login immediately
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #5) · Risk: Low · Effort: S
- Why: Revoked caregivers keep their login for up to 30 min (they can't act on jobs). Revoke their refresh tokens and check account status on each request.

### CR-012 — Login limits work behind a load balancer
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #5) · Risk: Low now, required before production · Effort: S
- Why: Behind a proxy, all users would share one limit. Configure forwarded headers for trusted proxies.

### CR-013 — Structured city/locality field on addresses
- Status: **Done** — approved by Sumit, reviewer APPROVE, merged 10 Dec 2026 · Risk: Medium (privacy) · Effort: M
- Why: The "area" shown to caregivers is taken from free text; "…, Flat 4B" would leak. Store city/locality separately.

### CR-014 — Show times in the elder's time zone (IST) in API messages
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #6) · Risk: Low · Effort: S

### CR-015 — Multiple browser tabs should not log the user out on refresh
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #6) · Risk: Low · Effort: S

### CR-016 — Show caregiver name on the elder's cancelled bookings
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #6) · Risk: Low · Effort: S

### CR-017 — Housekeeping: update README/docs for cookie login, update test SDK package, validate enum query strings
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #6) · Risk: Low · Effort: S
- Added by Sumit on 11 Dec 2026: fix compiler warning CS8620 (`ApiSecurityTests.cs`); refuse proxy addresses with leading zeros (e.g. `010.0.0.1`); DEPLOY.md diagnostic wording "when behind a proxy".

---
## Decisions on the reviewer's CR-001…CR-009 findings — approved by Sumit on 10 Dec 2026
1. CR-002: remove the elder's first name from open jobs (open jobs = service, time, area only).
2. CR-009: test-only dependency `Microsoft.AspNetCore.Mvc.Testing` 8.0.11 approved.
3. CR-004: close the revoke/accept race — verification checked inside the atomic update (accept, and start/complete).
4. CR-003: the atomic update on the rating step is accepted as part of CR-003.

---
## Proposed 10 Dec 2026 after Sumit confirmed launch markets India + UAE — waiting for Sumit

### CR-018 — Brand name, launch prices and India/UAE markets in the app
- Status: **Done** — approved by Sumit, reviewer APPROVE, merged 10 Dec 2026 · Risk: Low · Effort: M
- Why: Demo must show the real name and prices; UAE customers must see AED.
- Scope: rename app (name chosen by Sumit), country on each user (India/UAE) with INR/AED prices per service, updated service list and prices (see PM proposal), currency shown everywhere, demo data for both countries.

### CR-019 — "Care for parents in India" plan for families living in the UAE
- Status: **Done** — merged by Sumit (PR #2) · Risk: Low · Effort: M
- Why: Large NRI market — children in the UAE paying for parents' care in India. Family account in the UAE manages an elder in India, pays a monthly plan in AED.
- Plan (as proposed to Sumit): **AED 499/month** per elder in India — 4 nurse visits (weekly), 8 companion visits, SOS, monthly visit summary for the family. Online payment is not built yet: admin activates a plan after payment is received.

### CR-020 — Shareable demo hosting
- Status: **Done** — approved by Sumit, reviewer APPROVE, merged 10 Dec 2026 · Risk: Low · Effort: S
- Why: Demo people need a link. Small cloud hosting with demo data only, no real personal data.

#### Sumit's decisions, 10 Dec 2026
- Brand name: **RahatCare** (trademark/domain check still to do before public launch).
- Launch prices approved (INR / AED): Assisted bath 599 / 129 · Bed bath & hygiene 699 / 149 · Nurse home visit 799 / 199 · Wound care or injection 999 / 249 · Attendant 12-hr shift 899 / 450 · Nurse 12-hr shift 1,499 / 1,200 · Companion 1 hr 349 / 59 · Errands & groceries 90 min 399 / 79 · Doctor visit escort 3 hr 899 / 199. Platform keeps ~25%, caregiver ~75%. Membership 999 / 149 per month (not built yet; needs its own CR).
- CR-019 (UAE families → parents in India plan): not yet approved.

#### Reviewer findings on CR-010/013/018/020 — Sumit's decisions, 10 Dec 2026 (all approved)
1. CR-018: revert phone validation to the standard `[Phone]` check (international numbers allowed).
2. CR-020: no one-tap Admin login on the demo; demo admin password comes from a server environment variable.
3. CR-018: the approved 9-service catalogue is always seeded; only demo users depend on demo mode.
4. CR-020: fix the `docker run` example in the Dockerfile header (MigrateOnStartup).
5. CR-020: remove the forwarded-headers setting from DEPLOY.md until CR-012 is approved.
6. CR-018: migration sets approved AED prices for existing services.
- Backup branch of the in-review work pushed to GitHub (not merged), approved by Sumit.

#### Reviewer findings on CR-019 — Sumit's decisions, 10 Dec 2026 (approved)
1. Plan covers only visits scheduled inside the **paid period**; admin gets "Record next month's payment" to extend the plan by one month.
2. Plan visits keep their normal INR value (shown to caregivers); the family sees "Included in plan". **Caregivers are paid their usual ~75% share of the INR value** for plan visits.
4. The plan's service-list migration fails with a clear message if a plan service is missing.
- Finding 3 (retry on serialization failure) → follow-up for the PostgreSQL move (new CR when that is planned).
- Fixes verified by reviewer: APPROVE (11 Dec 2026). Pull request opened.

### CR-021 — Every change goes through a GitHub pull request merged by Sumit
- Status: **Approved by Sumit on 10 Dec 2026** → **Done** — merged by Sumit (PR #1)
- Why: Sumit approves and merges every change himself on GitHub.
- Scope: `CLAUDE.md` workflow and git rules; `.claude/agents/developer.md`, `project-manager.md`, `reviewer.md`. Docs only, no code.

### CR-022 — Small fixes after CR-019
- Status: **Done** — merged by Sumit (PR #3) · Risk: Low · Effort: S
- Scope:
  1. Make the month-end-sensitive test (`FamilyApiTests`, booking one hour ahead) independent of the real clock.
  2. Admin stats count a plan as active (and in plan revenue) only while its paid period has not lapsed; lapsed-but-Active plans shown separately as "Payment due".
  3. `.claude/agents/reviewer.md`: replace leftover "SahayCare" with "RahatCare".
  4. Added by Sumit on 11 Dec 2026: also rename "SahayCare" → "RahatCare" in `.claude/agents/developer.md`, `.claude/agents/project-manager.md` and `docs/PLAN.md`.

### CR-023 — Update the plan for India and UAE
- Status: **Approved by Sumit on 11 Dec 2026** ("update the plan for India and UAE") → **Done** — merged by Sumit (PR #4) · Risk: Low · Effort: S
- Scope: `docs/PLAN.md` rewritten for India + UAE (markets, prices, family plan, licensing, data rules, timeline, demo kit); `docs/STATUS.md` refreshed. Docs only.

#### Reviewer findings on CR-011/012 — Sumit's decisions, 11 Dec 2026 (all approved)
1. CR-011: refresh re-checks the user's security stamp and refuses if it changed during the refresh (no session survives a revoke).
2. CR-012 docs: DEPLOY.md client-IP step uses a method that works with our container; marked "to confirm on the real Azure setup".
3. CR-012 docs: Azure internal-network trust reworded as "expected; confirm with Microsoft's documentation".
4. CR-012: trusted-proxy config requires full IPv4 addresses and warns about public (non-private) ranges.

#### Reviewer findings on CR-014…017 — Sumit's decisions, 11 Dec 2026 (approved)
1. CR-015: logging out also revokes every token rotated from the presented one (follow `ReplacedById`); README and code comment describe the "thief rotates first" case.
2. CR-015 frontend: if browser storage is blocked, skip tab coordination instead of failing the refresh.

### CR-024 — Visit times in the parent's local time for families abroad
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #8) · Risk: Medium (wrong visit times for UAE families) · Effort: S
- Why: Found in the live demo: a family in Dubai booking for a parent in Pune enters the time in Dubai time; the visit is stored 1.5 h later in Pune time. Times must be entered and shown in the parent's (visit's) local time, with a label (e.g. "Pune time, IST").

#### Reviewer findings on CR-024 — Sumit's decisions, 11 Dec 2026 (approved)
1. Admin care-plan dates use the parent's country (add the elder's country to the plan subscription data) instead of hard-coded India.
2. An unknown or missing country shows times in UTC with a "UTC" label (matching the backend) instead of silently using IST.

### CR-025 — One-click demo in GitHub Codespaces
- Status: **Approved by Sumit on 11 Dec 2026** → **Done** — merged by Sumit (PR #7) · Risk: Low · Effort: S
- Why: Sumit and his co-founder can open a live, clickable demo in the browser without installing anything, and share it by link.
- Scope: `.devcontainer/` (pinned .NET 8 + Node), a demo start script that builds the frontend into the API and runs it with demo data on one port, port forwarding, README section. Dev/demo only — no change to the app itself.

#### Reviewer findings on CR-025 — Sumit's decisions, 11 Dec 2026 (approved)
1. Demo start generates a fresh random JWT key and a fresh admin password each time (admin password printed only in the codespace terminal, not in the README); demo runs in Production mode with demo settings (no Swagger / developer error page).
2. Start lock so two starts can't run at once.
4. README Codespaces steps marked "to confirm on first run".
- Note: login limit raised to 60/min for the demo only (demo script environment variable).

### CR-026 — Small follow-ups after CR-024 and CR-025
- Status: **Approved by Sumit on 14 Dec 2026** ("Fix the small items") → **Done** — merged by Sumit (PR #9) · Risk: Low · Effort: S
- Scope:
  1. Change log: CR-024 marked done.
  2. Blocked-booking message (unknown country): "Please contact us" only (changing the address doesn't change the country).
  3. `scripts/demo.sh`: generate the demo admin password without a pipe that could fail under `pipefail`; warn if the `DEMO_ADMIN_PASSWORD` secret is shorter than 12 characters.

---
## Elder features — approved by Sumit on 14 Dec 2026 ("top 6 plus physio and meals")

### CR-027 — Daily "I'm OK" check-in
- Status: **Approved by Sumit on 14 Dec 2026** → **Done** — merged by Sumit (PR #10) · Risk: Low · Effort: S
- Why: Elders living alone tap one big button each morning; if they miss it, family and the team are alerted.

### CR-028 — "Call me" button and WhatsApp booking link
- Status: **Approved by Sumit on 14 Dec 2026** → **Done** — merged by Sumit (PR #10) · Risk: Low · Effort: S
- Why: Many elders won't fill forms. One button asks the team to phone them back and book for them; a WhatsApp link opens a chat with the team (link only — no WhatsApp API integration yet).

### CR-029 — Medical ID card
- Status: **Approved by Sumit on 14 Dec 2026** → **Done** — merged by Sumit (PR #10) · Risk: Medium (sensitive health data) · Effort: M
- Why: Blood group, allergies, conditions, medicines, doctor, insurance — shown to the assigned caregiver and to the team in an SOS.

### CR-030 — Medicine reminders
- Status: **Approved by Sumit on 14 Dec 2026** → **Done** — merged by Sumit (PR #11) · Effort: M

### CR-031 — "Caregiver arrived" check-in
- Status: **Approved by Sumit on 14 Dec 2026** → **Done** — merged by Sumit (PR #11) · Effort: M

### CR-032 — Same caregiver again, and women-only option
- Status: **Approved by Sumit on 14 Dec 2026** → **Done** — merged by Sumit (PR #12) · Effort: S

### CR-033 — New services: physiotherapy and meals
- Status: **Approved by Sumit on 14 Dec 2026** → **Done** — merged by Sumit (PR #12) · Effort: S

#### Sumit's decisions for batches B and C, 14 Dec 2026 (approved)
1. CR-033 Physiotherapy (home session, 45 min): **₹799 / AED 249**, its own caregiver skill so only physiotherapists get these jobs.
2. CR-033 Meals (cook visits and prepares the day's meals, 2 hours): **₹499 / AED 119**, Helping Hand.
3. CR-028 WhatsApp numbers: to be provided later by Sumit; button hidden until set.
4. CR-032 Caregiver gender asked at sign-up (Female / Male / Prefer not to say); "women-only" bookings go only to caregivers who chose Female.
5. CR-032 Favourite caregiver gets the job first for **2 hours**, then it opens to all verified caregivers.
6. CR-031 Arrival selfie visible only to family and admin; deleted after **30 days**.

#### Reviewer findings on batch A (CR-027…029) — Sumit's decisions, 14 Dec 2026 (all approved)
1. CR-027: an unresolved missed check-in stays listed (team and family) until the team marks it handled — it must not disappear at local midnight.
2. CR-027: a caregiver can confirm "is OK" only while the visit is InProgress (button shown only then).
3. CR-029: simultaneous first saves of a Medical ID must not fail (update the existing row or retry).
4. CR-027: after the team marks "Called — all fine", the family card shows "Our team called — all fine".

#### Reviewer findings on batch B (CR-030, CR-031) — Sumit's decisions, 15 Dec 2026 (all approved)
1. CR-030: missed doses from the previous local day are also listed for the team and family (late-evening doses must not be lost at midnight).
2. CR-031: arrival selfie visible to the managing family, admin **and the elder themselves**; **not** to the caregiver who took it.
3. CR-030: editing a medicine's times keeps its earlier history (new times apply from the change onwards).
4. CR-030: switching a medicine back on counts only from the re-activation day.
5. CR-030: a dose can be marked taken from 1 hour before its time.
6. CR-031: the server strips hidden photo metadata (EXIF etc.) too, not only the browser.
7. CR-031: the selfie loads after renewing an expired login (and respects the API base URL).

#### Batch B re-review — Sumit's decision, 15 Dec 2026 (approved)
- CR-031 fix 6 completed: the server-side photo cleaner must also handle metadata after the first scan (progressive JPEG) and drop anything after the first end-of-image marker (appended images: HDR gain maps, multi-picture / motion photos); PNG keeps only an allow-list of chunks.

#### Batch C review — Sumit's decisions, 15 Dec 2026 (approved)
- CR-032: **keep** "⭐ <first name> asked for you" on the open job, shown only to the preferred caregiver (who has completed a visit for this elder). Approved exception to CR-002's "no elder name in open jobs".
- CR-032: the women-only check moves inside the atomic accept update.

---
### CR-034 — UI redesign for elders (phase 1: design system, elder and family experience)
- Status: **Approved by Sumit on 16 Dec 2026** ("need more attractive, impressive and user-friendly UI for elders … do changes at best on UI level") → **Done** — phase 1 merged by Sumit (PR #13); phase 2 = CR-035 (PR #14) · Risk: Medium (touches every screen; no backend or business-rule changes) · Effort: L
- Why: After watching the demo video, Sumit wants a more attractive, impressive and easier-to-use design so elders can use the app well.
- Scope (frontend only): a design system (colours, type, spacing, icons, components); bigger-and-simpler elder home; bottom navigation on phones; step-by-step booking; friendly confirmations instead of browser pop-ups; visit progress timeline; text-size and high-contrast controls; redesigned home, login, sign-up, family dashboard; accessibility (WCAG 2.1 AA); responsive for phones.
- Phase 2 (CR-035, after phase 1): caregiver and admin screens.
- Process: Sumit sees screenshots/video of phase 1 and gives feedback before the pull request is opened.

#### CR-034 — Sumit's design feedback, round 1 (16 Dec 2026)
Sumit reviewed the phase 1 before/after page and asked for changes in these areas, leaving the specific choices to the team (he can adjust them after seeing screenshots):
1. **Colours:** more premium.
2. **Home page:** headline wording, illustration, order of sections.
3. **Elder home:** the four big buttons, their order and names, the greeting.
4. **Booking:** number of steps and the quick time choices.
5. **Text:** size, wording; anything too formal or technical.
6. **Navigation:** the phone bottom bar and the names of its buttons.
7. **SOS dialog:** confirm the emergency numbers (checked 16 Dec 2026: India **112** national emergency, ambulance **108** or **102** depending on state; UAE ambulance **998**, police **999**, fire **997** — 112 is not an emergency line in the UAE).

### CR-035 — UI redesign phase 2: caregiver and admin screens
- Status: **Approved by Sumit on 16 Dec 2026** ("Phase 2 UI polish") → **Done** — merged by Sumit (PR #14) · Risk: Low–Medium (frontend only) · Effort: M–L
- Why: Phase 1 redesigned the elder, family and public screens; caregiver and admin screens only picked up the new colours and fonts.
- Scope (frontend only; no backend, API or business-rule changes; no new dependencies):
  - **Caregiver (phone-first):** bottom bar and clear sections (Today, Open jobs, History/earnings); a visit "next step" flow (arrived → start → complete) with the health card, medicines and "I saw them OK" in one place; earnings card; clearer verification banner; friendly empty states.
  - **Admin:** tabbed layout with count badges (Alerts, Care plans, Caregivers, Bookings, Overview); SOS cards with elapsed time and big Call buttons; consistent alert lists (missed check-ins, missed medicines, call-backs); tables become cards on phones; search/filter; tab title shows the number of open alerts; "last updated" indicator.
  - Shared: replace remaining emoji headings with the icon set, loading skeletons, empty states, consistent chips; keep accessibility results (axe 0 violations, WCAG AA contrast, no sideways scroll).
- Not included (needs Sumit's separate approval): map links (they would put visit addresses into third-party URLs), sound alerts for new SOS, notifications.
- Process: Sumit sees before/after screenshots before the pull request.

### CR-036 — Make the intermittent refresh test diagnosable (and fix any real cause)
- Status: **Approved by Sumit on 17 Dec 2026** → Diagnosis done: **real bug found** (see CR-040) · test now reports every request's status and body → Pull request opened · Risk: Low (tests; app code only if a real timing gap is found) · Effort: S
- Why: `MultiTabRefreshApiTests.ConcurrentRefreshWithTheSameToken_BothSucceed` (CR-015) failed once in about 50 runs and could not be explained. A test that fails now and then with no explanation can hide a real problem.
- Scope: record the status code and body of every parallel request when an assertion fails; reproduce under load; if the cause is a real race or lock timeout in the app, report it as a proposed fix (needs Sumit's approval) — do not change app behaviour without approval.

### CR-037 — Notifications plan (document only)
- Status: **Approved by Sumit on 17 Dec 2026** → Reviewer findings applied → Pull request opened · Risk: None (no code) · Effort: S
- Why: Missed check-ins, missed medicines, SOS and "caregiver arrived" only show inside the app, so someone must watch the dashboard. Sumit asked for a plan for SMS / WhatsApp alerts.
- Scope: `docs/NOTIFICATIONS_PLAN.md` — what to send to whom, channels, providers and indicative costs for India and the UAE, rules and consent, privacy (no health details in messages), architecture, rollout and decisions needed from Sumit. Nothing is built until Sumit approves a follow-up CR.

### CR-038 — Usable phone numbers and structured emergency contacts (notifications step 0)
- Status: **Approved by Sumit on 17 Dec 2026** (with the PM's four recommendations) → Reviewer APPROVE (re-check) → Pull request opened · Risk: Low–Medium (sign-up and family forms; no real users yet) · Effort: M
- Why: `User.Phone` is stored as typed (no country code) and the emergency contact is free text, so nothing can be messaged reliably (see `docs/NOTIFICATIONS_PLAN.md`, step N0).
- Scope: phone numbers stored in international (E.164) form for elders, families, caregivers, doctor and emergency contact (hand-written rules for India and the UAE + a general international check; no new library); structured emergency contact (name, relationship, phone, consent tick + timestamp); country-aware phone fields; "Call my family" uses the structured phone; migration converts existing numbers by country and flags unclear ones; consent sentence drafted by the PM (to be reviewed by a lawyer before real users).
- Decisions (Sumit, 17 Dec 2026): (1) hand-written validation, no library; (2) PM's draft consent wording for demo and pilot, lawyer review before real users; (3) emergency contact **required** for elders who sign up for themselves, optional when family manages the parent; (4) caregivers' phone numbers use the same format.
- Not included: sending any message, choosing a provider, login codes (OTP). Nothing leaves our system in this CR.

### CR-039 — Front pages redesign: three premium public pages, smaller type
- Status: **Approved by Sumit on 17 Dec 2026** ("make 3 pages of the 1st intro page … premium looks for front pages … fonts also very big … use your best design") → Reviewer APPROVE → Pull request opened · Risk: Low (frontend only; public pages) · Effort: M
- Why: After watching the latest demo video, Sumit found the single long intro page "weird": a boxed hero with very large fonts, an illustration cut off at 1280×720, and everything on one page.
- Scope (frontend only; no backend/API changes; no new dependencies; only true claims — no testimonials, ratings, counts, certifications or stock photos):
  1. **Three public pages:** Home (`/`), Services and prices (`/services`), For families abroad (`/families`), with a premium public header (Home · Services · For families · Log in · Sign up · Text size; phone menu) and footer.
  2. **Premium look:** editorial, airy layout; refined hero that fits above the fold at 1280×720 and 1440×900; richer inline-SVG illustrations; gold hairlines, soft shadows; subtle motion that respects reduced-motion.
  3. **Smaller, better-proportioned type on the public pages** (headline ≈ 44px, section titles ≈ 30px, body ≈ 17px on computers), still accessible (text-size control, AA contrast).
  4. Log in and Sign up pages share the premium public frame.

### CR-040 — Concurrent login renewals can fail with "database is locked" and log users out
- Status: **Approved by Sumit on 18 Dec 2026** (fixes A, B and D) → Reviewer APPROVE → Pull request opened · Risk: Low · Effort: S
- Finding (CR-036): when several browser tabs renew the login at the same moment, one request can get HTTP 500 (`SQLite Error 5: database is locked`, while saving the new refresh token) and the frontend then logs the user out. Measured: 1 in 200 on a quiet machine; 9% under load; 4.7% with production-like settings; 0 of 600 with WAL.
- **Worse than one tab logging out:** the rotation of the old token and the insert of the new one are not in one transaction. If the insert fails, the old token stays "used" with no successor; after the 30-second grace, the next renewal counts as token reuse and **ends every session of that user on every device**.
- Approved fix: **(A)** SQLite WAL mode at startup (one-time `PRAGMA journal_mode=WAL`) plus an explicit busy timeout; **(B)** the frontend retries a failed renewal once and logs the user out only on a real 401 (not on a server error or network error); **(D)** rotation and new-token insert in one transaction (or retry the insert) so a failed insert never leaves the old token rotated — with a test that forces the insert to fail and checks the old token can still be renewed. (C, avoiding `RETURNING`, only if A and D are not enough.)
- WAL notes: fine on the local `/data` volume and Codespaces; **unsafe on network file systems** (Azure Files / App Service `/home` — `docs/DEPLOY.md` must say so); backups must include or checkpoint the `-wal` file; several instances still need PostgreSQL.
- **Result (18 Dec):** stress test 0 failures in 1,200 runs (was 55); reviewer re-ran 400 parallel renewals, 0 failures; 310/310 tests ×3. Minor open notes: DB errors before the retry loop return 500 instead of 503; other 4xx (408/429) on renewal log out; focus is not moved after "Try again"; worst-case request can hold ~45 s before 503.

### CR-041 — Go-live plan for 1 January 2027 (document only)
- Status: **Approved by Sumit on 18 Dec 2026** ("Plan for this date for go live") → Pull request opened · Risk: None (no code) · Effort: S
- Scope: `docs/GO_LIVE_PLAN_1_JAN_2027.md` — honest feasibility, what "go live on 1 Jan" can mean, launch blockers, day-by-day plan, decisions needed from Sumit, go/no-go gates, fallback dates, risks and indicative costs. Nothing is built or deployed by this document; each item becomes its own change request that Sumit approves.

## Go-live build for the private beta (1 Jan 2027) — CR-042 to CR-047
Approved by Sumit on 18 Dec 2026 ("Approve all six"), as proposed in `docs/GO_LIVE_PLAN_1_JAN_2027.md` §4–6. Each CR gets its own branch and pull request. Only for the invite-only beta (≤ 15 families, "beta" wording, payments by hand).

### CR-042 — Hosting and automatic deploy (Azure)
- Status: **Approved by Sumit on 18 Dec 2026** → Waiting for Azure account, domain and access · Risk: Medium · Effort: M (2–3 d)
- Scope: Azure resource group, staging and production, custom domain + HTTPS, GitHub Actions build/test/deploy (deploys to production only on a manual approval by Sumit), secrets in Key Vault, Docker image built and run for the first time. No deploy to production without Sumit's separate release approval.

### CR-043 — Production database: PostgreSQL
- Status: **Approved by Sumit on 18 Dec 2026** → Reviewer APPROVE → Pull request opened · Risk: High (riskiest item) · Effort: L (4–6 d)
- Scope: PostgreSQL support in the data layer (SQLite stays for tests/demo), regenerated migrations, fix SQLite-only code (raw SQL, booking/plan locking), all tests green on both databases. Decision point Tue 22 Dec; if not green by Thu 24 Dec, fall back to one VM with SQLite + WAL + nightly backup (beta only, ≤ 15 families).

### CR-044 — Production configuration, first admin, security headers
- Status: **Approved by Sumit on 18 Dec 2026** → Reviewer APPROVE → Pull request opened · Risk: Medium · Effort: M (2 d)
- Scope: demo mode off and no demo users in production; one-time secure first-admin creation (secret from environment, not in git); forwarded headers (CR-012) configured; security headers (HSTS, CSP, no sniffing/framing); CORS locked to the domain; friendly error pages; logs without personal data.

### CR-045 — Backups and monitoring
- Status: **Approved by Sumit on 18 Dec 2026** → Queued · Risk: Low · Effort: S–M (1–2 d)
- Scope: nightly backup to separate storage, a restore drill, uptime check on `/api/health`, alert on errors (email/WhatsApp), log retention.

### CR-046 — Legal pages and consent
- Status: **Approved by Sumit on 18 Dec 2026** → PM drafting; lawyer review before real users · Risk: Low (legal risk if unreviewed) · Effort: S
- Scope: Privacy Policy, Terms of Use, caregiver agreement, consent wording (v1 → lawyer-reviewed), linked from footer and sign-up. India DPDP Act and UAE PDPL points; health data.

### CR-047 — SOS service hours text
- Status: **Approved by Sumit on 18 Dec 2026** → Waiting for service hours · Risk: Low · Effort: XS
- Scope: show when the SOS desk is staffed, on the SOS screen and the plan page, so no family expects a response outside those hours.

### CR-048 — Terms/Privacy acceptance and caregiver selfie consent
- Status: **Approved by Sumit on 18 Dec 2026** ("Approve all four") → Waiting for lawyer-reviewed wording and for CR-043 (schema change) · Risk: Low–Medium · Effort: S–M (1–2 d)
- Scope: tick box at sign-up for Terms and Privacy Policy (version and time recorded); caregiver consent to arrival selfie and GPS (version recorded); note for family members that the parent has agreed. Found by the code check of the legal drafts.

### CR-049 — "Close my account and delete my data" request
- Status: **Approved by Sumit on 18 Dec 2026** → Queued after CR-043 (schema change) · Risk: Low · Effort: S (1 d)
- Scope: a button that creates a deletion request with a due date for the team (admin list); the team deletes by hand in this beta. Self-service delete and export come after the beta.

### CR-050 — Limit what a caregiver sees of the Medical ID
- Status: **Approved by Sumit on 18 Dec 2026** → Reviewer APPROVE → Pull request opened · Risk: Low · Effort: S
- Scope: after accepting, the caregiver no longer sees insurance provider/policy number or the doctor's phone; the rest of the Medical ID and medicine schedule only on the visit day (booking day, local time). Tests for every caregiver-facing endpoint. Privacy draft and brief updated to match.

### CR-051 — Honest consent wording and a stale comment
- Status: **Approved by Sumit on 18 Dec 2026** → Reviewer APPROVE → Pull request opened · Risk: Low · Effort: XS
- Scope: reword the emergency-contact and family consent sentences so they do not promise automatic messages the app does not send yet (new consent version `v2-2026-12`; old records keep their version); fix the comment in `CareTrackingController.cs` that says the caregiver can see the arrival selfie.
- **CR-050/051 result (18 Dec):** reviewer APPROVE; 405/405 tests ×3; no schema change. Amendment **approved by Sumit on 18 Dec 2026**: a visit still In Progress at local midnight (overnight care) keeps the caregiver's Medical ID access (reduced view) until it is completed; Accepted-not-started stays visit-day only.
- **Known limitations accepted for the beta (reviewer, 18 Dec):** a visit left In Progress keeps the caregiver's reduced Medical ID access until it is completed or cancelled (no auto-expiry; cheap fix if wanted: cap at 24 h or an admin sweep); after midnight an In Progress caregiver can mark the new day's doses as given (2-hour early limit applies; recorded as marked by Caregiver).
- **CR-043 result (18 Dec):** reviewer APPROVE after one round of changes (PostgreSQL connection-string check, migration pointers, test DB cleanup, frozen seed). SQLite 417/417 ×3; PostgreSQL 16: 410 passed + 7 SQLite-only skipped ×3 (developer ×5); no pending model changes for either context. Not yet tried on Azure's managed PostgreSQL (TLS, firewall, migration role: check during CR-042/044). Two migration sets from now on: every model change needs a migration for both.
- **CR-044 result (18 Dec):** reviewer APPROVE after two rounds of changes (demo accounts already in a database; first admin race; demo mode on PostgreSQL; public sign-up with a demo email could lock production out). SQLite 482/482 ×3; PostgreSQL 473 passed + 9 SQLite-only skipped; no schema change. Needed from Sumit at go-live: production domain, Azure front-end address range for forwarded headers (CR-012), first admin's email; any hosted demo must now run with `ASPNETCORE_ENVIRONMENT=Demo`. Follow-ups not done: Cross-Origin-Opener-Policy, friendly bodies for empty 401/404, HSTS includeSubDomains/preload once the domain is settled.
