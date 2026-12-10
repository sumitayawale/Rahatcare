# SahayCare — Plan from build to live

**Owner:** Sumit (Founder & CEO) · **Prepared by:** Project Manager agent · **Start date:** Thu 10 Dec 2026
**Target go-live:** Mon 12 Apr 2027 (about 18 weeks), subject to Sumit's go/no-go at each gate.

> Assumptions to confirm with Sumit: launch market is **India** (₹ pricing, a first city such as Pune), the product name "SahayCare" is a working name, and the service prices in the demo are placeholders.

---

## 1. Product in one line
One app where an elder (or their family) books **verified caregivers at home** for **Bathing**, **Nursing** and **Helping Hand** (companionship, errands, doctor visits), with a one-tap **SOS** and an operations dashboard for our team.

## 2. Who uses it
| User | Main jobs |
|---|---|
| Elder / family | Browse services → book a time → see who is coming → rate → SOS in emergencies |
| Caregiver (nurse, attendant, helper) | Register with skills → get verified → accept matching jobs → start / complete visits → see earnings |
| Admin (our ops team) | Verify caregivers, watch bookings, respond to SOS, see business numbers |

## 3. Team & approval gates
Sumit approves **every** change (see `CLAUDE.md`). On top of the per-change approvals, these are the phase gates:

| Gate | When | Sumit decides |
|---|---|---|
| **G0** | 10 Dec 2026 | Start the MVP build ✅ (given) |
| **G1** | 11 Dec 2026 | MVP is good enough to demo? Who to demo to? |
| **G2** | 28 Dec 2026 | Which feedback goes into v1 (scope freeze) |
| **G3** | 5 Mar 2027 | v1 is feature-complete and secure → go to pilot |
| **G4** | 2 Apr 2027 | Pilot succeeded → **go / no-go for live** |
| **G5** | 12 Apr 2027 | Final production deploy |

---

## 4. Phases & timeline

### Phase 0 — MVP build · 10 Dec 2026 · ✅ Done
Working demo app, running locally:
- Sign-up / login for Elders and Caregivers (JWT), Admin account
- Service catalogue: 8 services across Bathing, Nursing, Helping Hand
- Booking flow: Requested → Accepted → In progress → Completed, cancel, release, 1–5★ rating
- Caregiver dashboard: open jobs matching skills, schedule, earnings; unverified caregivers can't accept
- Admin dashboard: stats, caregiver verification, all bookings, SOS alerts
- One-tap SOS for elders
- Elder-friendly UI (large text, big buttons, high contrast), works on mobile
- 7 automated tests on the booking rules; end-to-end flow checked in a browser

### Phase 1 — Demo to experienced people · 11 Dec → 24 Dec 2026 (2 weeks)
| Step | Owner | Date |
|---|---|---|
| Sumit picks 8–12 demo people: 2–3 geriatric nurses / caregivers, 2–3 home-care agency owners, 3–4 families with elderly parents, 1 doctor | Sumit | 11–12 Dec |
| Host a shareable demo (staging on Azure, demo data) — *needs Sumit approval (CR)* | Dev + PM | 14–15 Dec |
| 30-min demo sessions using the script in §7 | Sumit + PM | 15–22 Dec |
| Collect feedback (form in §7), score each item by value and effort | PM | ongoing |
| Feedback report + proposed v1 scope | PM | 24 Dec |
| **G2: Sumit freezes v1 scope** | Sumit | 28 Dec |

### Phase 2 — Build v1 (production features) · 4 Jan → 12 Feb 2027 (3 two-week sprints)
Likely scope (final list decided at G2):

**Sprint 1 (4–15 Jan): foundation**
- PostgreSQL (or Azure SQL) + EF Core migrations instead of SQLite
- Phone number + OTP login (elders find passwords hard); family accounts that manage one or more elders
- Caregiver onboarding: ID/KYC and certificate upload, police-verification status, admin review queue
- CI pipeline (GitHub Actions): build, tests, lint on every PR

**Sprint 2 (18–29 Jan): bookings that work in real life**
- Caregiver availability slots + service area (pincode / distance) matching
- Recurring bookings (e.g. bath every morning), reschedule
- Notifications: SMS / WhatsApp / push for booking confirmed, caregiver on the way, completed
- SOS v2: alert emergency contact by SMS + call-centre escalation, location sharing

**Sprint 3 (1–12 Feb): money & trust**
- Online payments (e.g. Razorpay: UPI/cards) + pay-after-visit option, invoices, refunds and a cancellation policy
- Caregiver payouts report, ratings average on caregiver profile
- Care notes per visit (vitals recorded by the nurse, visible to family)
- Hindi + one regional language; installable app on phones (PWA)

### Phase 3 — Hardening, security & compliance · 15 Feb → 5 Mar 2027 (3 weeks)
- Security: OWASP Top-10 review, automated scan (ZAP), external penetration test, dependency scanning
- Privacy & legal: India **DPDP Act 2023** consent and privacy notice, data-retention policy, terms of service, caregiver agreements, insurance for caregivers / liability (legal advisor)
- Performance: load test (e.g. 500 concurrent users), DB indexes, caching
- Ops: environments **Dev → Staging → Production**, infrastructure as code, monitoring & alerts (Application Insights), daily backups with a tested restore, error tracking
- Accessibility check (WCAG 2.1 AA) with 3–5 real elderly users
- **G3: Sumit approves pilot**

### Phase 4 — Pilot (soft launch) · 8 Mar → 2 Apr 2027 (4 weeks)
- One city / neighbourhood, ~20 families and ~10 verified caregivers, real bookings
- Ops team on call for SOS; weekly review with Sumit
- Success criteria (to agree with Sumit): ≥ 85% bookings fulfilled on time, average rating ≥ 4.3★, 0 critical bugs, SOS response < 5 min, ≥ 50% families book again
- Fix-only changes (each still approved by Sumit)
- **G4: Sumit's go / no-go for public launch**

### Phase 5 — Go live · Week of 12 Apr 2027
Release checklist (PM runs it, Sumit signs it):
- [ ] All CRs in the release approved by Sumit and reviewed by Reviewer
- [ ] All tests green on CI; staging smoke test passed
- [ ] Pen-test findings fixed (no high/critical open)
- [ ] Production secrets in Key Vault; demo data and demo logins **disabled**
- [ ] DB backup taken; rollback plan written and tried on staging
- [ ] Monitoring dashboards and alerts on; on-call rota set
- [ ] Privacy policy, terms and consent screens live
- [ ] Support phone / WhatsApp line staffed
- [ ] **Sumit's written GO**
Then: deploy (blue/green slot swap), smoke test, announce.

### Phase 6 — Hypercare & growth · from 12 Apr 2027
- 2 weeks hypercare: daily bug triage, daily metrics to Sumit
- Then monthly releases; roadmap: native mobile apps, physiotherapy, medicine delivery, partner hospitals, family video check-ins, subscription plans

---

## 5. Target production architecture
```
Elders / families / caregivers (mobile web, PWA)
        │ HTTPS
Azure Front Door / CDN ──► React app (Azure Static Web Apps)
        │
        ▼
ASP.NET Core 8 API (Azure App Service, staging + prod slots)
   ├─ Azure Database for PostgreSQL (private network, daily backups)
   ├─ Azure Blob Storage (caregiver KYC docs, encrypted)
   ├─ Azure Key Vault (JWT key, payment & SMS keys)
   ├─ SMS / WhatsApp provider, payment gateway
   └─ Application Insights (logs, metrics, alerts)
CI/CD: GitHub Actions → Dev → Staging → (Sumit approval) → Prod
```

## 6. Top risks
| Risk | Mitigation |
|---|---|
| Caregiver safety / trust | KYC + police verification, ratings, ID shown before visit, SOS |
| Medical liability for nursing | Only registered nurses for nursing services, clear scope, insurance, legal review |
| Not enough caregivers at launch | Partner with 2–3 existing home-care agencies for supply |
| Elders struggle with the app | OTP login, large UI, family accounts, phone booking via ops team |
| Sensitive data leak | DPDP compliance, encryption, least-privilege access, pen test |
| Scope creep delays launch | Scope freeze at G2; every change via a CR approved by Sumit |

## 7. Demo kit (for Phase 1)

**Demo script (≈ 20 min)**
1. Home page → what the product is (1 min)
2. Log in as **Elder** → browse services → book "Assisted Bath" for tomorrow 10 am with a note (4 min)
3. Log in as **Caregiver** → see the open job → accept → start → complete (4 min)
4. Back as **Elder** → see the caregiver's name and phone → rate 5★ → press **SOS** (3 min)
5. Log in as **Admin** → stats, SOS alert with emergency contact, verify a new caregiver (4 min)
6. Open discussion (rest of the time)

Demo logins (local/demo only): `elder@eldercare.demo`, `caregiver@eldercare.demo`, `admin@eldercare.demo`, password `Demo@123`.

**Feedback questions**
1. Would you (or your parents) use this? What would stop you?
2. Which service is most needed? What is missing?
3. Are the prices realistic for your city?
4. What would make you trust a caregiver coming into the home?
5. Was anything confusing or hard to read?
6. For care professionals: what goes wrong in real home visits that the app should handle?
7. Score 1–10: how likely are you to recommend it?
