# RahatCare — Plan from build to live (India & UAE)

**Owner:** Sumit (Founder & CEO) · **Prepared by:** Project Manager agent · **Started:** 10 Dec 2026 · **Updated:** 11 Dec 2026
**Target go-live:** Mon 12 Apr 2027 — India home care + UAE family plan. UAE home care follows once a licensed partner is in place (target Q3 2027).
Every date below is a target; Sumit decides go / no-go at each gate.

> **Still to confirm before public launch:** trademark and domain check for "RahatCare" in India and the UAE; legal advice on UAE health licensing and health-data rules; first launch cities (working assumption: Pune, then Dubai).

---

## 1. Product in one line
One app where an elder — or their family, wherever they live — books **verified caregivers at home** for **Bathing**, **Nursing** and **Helping Hand**, with one-tap **SOS**, a monthly **care plan** for families abroad, and an operations dashboard for our team.

## 2. Markets
| | India | UAE |
|---|---|---|
| Who pays | Elders and families in India | (a) UAE families paying for parents in India — **family care plan**; (b) elders and families in the UAE |
| Where care is delivered | India | (a) India · (b) UAE |
| Currency | ₹ INR | AED |
| Licensing | Nursing only by registered nurses; platform operates as an aggregator | Home nursing must go through a **DHA (Dubai) / DOH (Abu Dhabi) / MOHAP licensed home-healthcare provider** — start via a licensed partner |
| Data rules | DPDP Act 2023 | UAE PDPL; health data law (Federal Law No. 2 of 2019) — health data of UAE patients likely must stay in the UAE |
| Launch | Home care at go-live | Family plan (care in India) at go-live; UAE home care after partner + licence (target Q3 2027) |

**Why this order:** the family plan earns AED from day one while all care is delivered in India, so it needs no UAE health licence. UAE home care waits until a licensed partner is signed.

## 3. Who uses it
| User | Main jobs |
|---|---|
| Elder (India or UAE) | Browse services → book → see who is coming → rate → SOS |
| Family member (e.g. in Dubai, parents in Pune) | Add parents → request the care plan → book visits → see monthly summary → SOS on a parent's behalf |
| Caregiver (nurse, attendant, helper) | Register in their country → get verified → accept matching jobs → start/complete → see earnings (75% share) |
| Admin (our ops team) | Verify caregivers, activate plans and record payments, respond to SOS, watch bookings and revenue (₹ and AED separately) |

## 4. Prices (approved by Sumit, 10 Dec 2026)
| Service | India | UAE |
|---|---|---|
| Assisted bath (60 min) | ₹599 | AED 129 |
| Bed bath & hygiene (45 min) | ₹699 | AED 149 |
| Nurse home visit (30 min) | ₹799 | AED 199 |
| Wound care or injection (45 min) | ₹999 | AED 249 |
| Attendant, 12-hour shift | ₹899 | AED 450 |
| Nurse, 12-hour shift | ₹1,499 | AED 1,200 |
| Companion walk & chat (60 min) | ₹349 | AED 59 |
| Errands & groceries (90 min) | ₹399 | AED 79 |
| Doctor visit escort (3 hr) | ₹899 | AED 199 |

**Family care plan — "Parents in India":** AED 499/month per parent: 4 nurse visits + 8 companion visits a month, SOS, monthly summary.
**Membership (not built yet):** ₹999 / AED 149 per month (price approved). Benefits are *proposed, to be decided in the membership CR* — e.g. 24×7 SOS response, one free nurse visit a month, 10% off.
**Revenue:** platform keeps ~25% of each visit, caregiver ~75%. Plan: AED 499 (≈ ₹11,500) vs. ≈ ₹4,500 caregiver cost if all 12 visits are used → ≈ ₹7,000/month per family.

## 5. Team & approval gates
Sumit approves every change and merges every pull request (see `CLAUDE.md`).

| Gate | Target | Sumit decides |
|---|---|---|
| **G0** | 10 Dec 2026 | Start the build ✅ |
| **G1** | 15 Dec 2026 | App is ready to demo; who to demo to (India and UAE) |
| **G2** | 4 Jan 2027 | v1 scope freeze from demo feedback |
| **G3** | 8 Mar 2027 | v1 is feature-complete, secure and compliant → pilot |
| **G4** | 2 Apr 2027 | Pilot succeeded → go / no-go for live |
| **G5** | 12 Apr 2027 | Production deploy (India + UAE family plan) |
| **G6** | Q3 2027 | UAE home care: partner signed, licence confirmed → go live in Dubai |

---

## 6. Phases & timeline

### Phase 0 — Build the demo app · 10–11 Dec 2026 · ✅ Done
All approved by Sumit, reviewed, merged on GitHub (`sumitayawale/rahatcare`):
- Elder, caregiver and admin apps; booking flow; ratings; SOS
- Security & privacy: caregivers see only "Locality, City" until they accept; verified caregivers only; no double booking; httpOnly cookie login; rate-limited login
- RahatCare brand; India (₹) and UAE (AED) with approved prices; country matching
- Family accounts and the "Parents in India" care plan (paid-month coverage, admin payment recording, caregiver 75% earnings)
- Database migrations; app packaged for hosting (Dockerfile + Azure guide)
- 163 automated tests

### Phase 1 — Demos · 14 Dec 2026 → 2 Jan 2027
| Step | Owner | Target |
|---|---|---|
| Choose 10–14 demo guests: 2–3 nurses/caregivers in Pune, 2 home-care agency owners (India), 3–4 families in India, **3–4 Indian families living in the UAE**, 1 doctor; optionally 1 UAE home-healthcare provider | Sumit | 14 Dec |
| Shareable demo link (Azure, demo data only) — needs Azure account + Sumit's deploy approval | Sumit + PM | 16 Dec |
| 30-min demos with the script in §9 | Sumit + PM | 16–31 Dec |
| Feedback report + proposed v1 scope | PM | 2 Jan |
| **G2: Sumit freezes v1 scope** | Sumit | 4 Jan |

### Phase 2 — Build v1 · 4 Jan → 26 Feb 2027 (4 two-week sprints)
Final list decided at G2. Likely:

**Sprint 1 (4–15 Jan) — foundation**
- PostgreSQL instead of SQLite (incl. retry on serialization errors); CI on every pull request
- Phone + OTP login (India +91, UAE +971 and international numbers for families abroad)
- Caregiver onboarding: ID/KYC and certificate upload, police-verification status

**Sprint 2 (18–29 Jan) — payments**
- India: Razorpay (UPI, cards); UAE: a UAE payment gateway (cards, Apple Pay) — to be chosen
- Online payment for the family care plan (monthly auto-renew), invoices with VAT (UAE 5%) / GST (India 18%) as applicable, refunds and cancellation policy
- Membership plan (₹999 / AED 149)

**Sprint 3 (1–12 Feb) — care quality & communication**
- Nurse care notes and vitals per visit, shown in the family's monthly summary
- WhatsApp / SMS / push notifications (booking confirmed, caregiver on the way, visit done, SOS)
- SOS v2: alert emergency contact and on-call team; location sharing
- Caregiver availability and service-area matching; recurring bookings

**Sprint 4 (15–26 Feb) — languages & family features**
- Hindi, Marathi and **Arabic (right-to-left)** alongside English
- Parents can get their own simple login; families manage/cancel their plan themselves
- Installable app on phones (PWA)

### Phase 3 — Hardening, security & compliance · 1 → 8 Mar 2027
- Security: OWASP review, automated scan, external penetration test
- **India:** DPDP consent and privacy notice, data retention
- **UAE:** PDPL privacy notice and consent; health-data residency — host UAE patient health data in a UAE region (e.g. Azure UAE North) and India data in India (Azure Central India), as confirmed by legal advice
- Terms of service, caregiver agreements, insurance (India and UAE)
- Load test, monitoring and alerts, daily backups with a tested restore, accessibility check with elderly users
- **G3: Sumit approves pilot**

### Phase 4 — Pilot · 9 Mar → 2 Apr 2027
- **Pune:** ~20 families, ~10 verified caregivers, real bookings
- **UAE families:** ~10 families in Dubai/Abu Dhabi with parents in Pune on the care plan
- Weekly review with Sumit. Success criteria: ≥ 85% visits on time, ≥ 4.3★ average, 0 critical bugs, SOS answered < 5 min, ≥ 60% of plan families renew for a 2nd month
- **G4: Sumit's go / no-go**

### Phase 5 — Go live · week of 12 Apr 2027
Release checklist (PM runs it, Sumit signs it):
- [ ] All changes merged by Sumit through reviewed pull requests; CI green; staging smoke test passed
- [ ] Pen-test findings fixed (no high/critical open)
- [ ] Demo mode and demo accounts **off** in production; secrets in Key Vault
- [ ] Database backup taken; migration bundle applied; rollback tried on staging
- [ ] Payments live in both currencies; test transaction refunded
- [ ] Privacy notices and consent screens live (India + UAE); legal sign-off
- [ ] Monitoring, alerts and on-call rota; support phone / WhatsApp staffed in India and for UAE families
- [ ] **Sumit's written GO**

### Phase 6 — UAE home care · target Q3 2027
- Sign a partnership with a licensed UAE home-healthcare provider (or obtain our own licence)
- UAE caregivers onboarded through the partner; UAE data hosted in the UAE
- UAE pilot in Dubai, then **G6** go-live
- Later: native mobile apps, physiotherapy, medicine delivery, hospital partners, more Indian cities, other GCC countries

---

## 7. Target production architecture
```
Elders, families (India / UAE / abroad), caregivers — mobile web / PWA
        │ HTTPS
Azure Front Door ──► RahatCare app (API + React, one deployable)
        │                    ├─ India deployment: Azure Central India
        │                    └─ UAE deployment:  Azure UAE North (when UAE home care starts)
        ▼
   PostgreSQL per region (private network, daily backups)
   Blob Storage (KYC docs, encrypted) · Key Vault (secrets)
   Payments: Razorpay (INR), UAE gateway (AED) · WhatsApp/SMS provider
   Application Insights (logs, alerts)
CI/CD: GitHub Actions → staging → (Sumit merges & approves) → production
```

## 8. Top risks
| Risk | Mitigation |
|---|---|
| UAE health licensing | Launch UAE with the family plan (care in India); UAE home care only via a licensed partner |
| Health-data residency (UAE) | Separate UAE region for UAE patient data; legal sign-off before G6 |
| Caregiver safety and trust | KYC + police verification, ratings, details shared only after acceptance, SOS |
| Not enough caregivers | Partner with 2–3 Pune agencies; caregiver earnings 75% |
| Plan families don't renew | Monthly summary with care notes; WhatsApp updates; quality checks on plan visits |
| Payments across two countries | One gateway per currency; never mix INR and AED in reports |
| Scope creep | Scope freeze at G2; every change via an approved CR and a pull request Sumit merges |

## 9. Demo kit (Phase 1)

**Demo script (≈ 25 min)**
1. Home page — what RahatCare is (1 min)
2. **Elder in Pune:** browse services in ₹ → book "Assisted Bath" with a note, **time set to about 31 minutes from now** (a visit can be started from 30 minutes before its time) (4 min)
3. **Caregiver in Pune:** sees only "Camp, Pune" → accept → full details appear → start → complete; earnings 75% (4 min)
4. **Elder:** sees caregiver name and phone → rate 5★ → SOS (3 min)
5. **Family in Dubai (mother in Pune):** My parents → plan status "Nurse visits x of 4" → book an included visit → monthly summary → SOS for mother (5 min)
6. **Elder in Dubai:** prices in AED, address without PIN (2 min)
7. **Admin:** stats in ₹ and AED, care plans (activate / record payment / payment due), SOS alert with family contact; register a new caregiver beforehand to show **verify**, or show revoke / verify on a demo caregiver (4 min)
8. Discussion

**Before each demo:** if the month has changed since the demo server started, log in as admin and click **Record next month's payment** on the demo family's plan; on the last day of a month, book the family visit for today rather than tomorrow.

Demo logins (demo only, password `Demo@123`): `elder@rahatcare.demo` (Pune), `caregiver@rahatcare.demo` (Pune), `elder.dubai@rahatcare.demo`, `caregiver.dubai@rahatcare.demo`, `family.dubai@rahatcare.demo`. The admin demo password is set on the server.

**Feedback questions**
1. Would you (or your parents) use this? What would stop you?
2. Which service is most needed? What is missing?
3. Are the prices right for your city (Pune / Dubai)?
4. **UAE families:** would you pay AED 499/month for your parents' care in India? What must the monthly summary show?
5. What would make you trust a caregiver coming into the home?
6. Was anything confusing or hard to read?
7. Care professionals: what goes wrong in real home visits that the app should handle?
8. Score 1–10: how likely are you to recommend it?
