# RahatCare — Go-live plan for 1 January 2027

**For:** Sumit (Founder & CEO) · **Prepared by:** Project Manager agent · **Date:** Fri 18 Dec 2026 · **Change request:** CR-041 (document only)
**Time left:** 14 days (13 working days, with 25 Dec and 1 Jan on the calendar).

---
## 1. Straight answer
| Question | Answer |
|---|---|
| **Full public launch on 1 Jan (India + UAE, open to everyone, marketing on)?** | **No.** It would not be safe: the app has never run on a real server, has no managed database, no privacy policy or terms, no real caregiver base, no alerts to families, and no staffed SOS desk. |
| **Private beta on 1 Jan (invite-only, ~15 families, ~8 verified caregivers, run by hand where the app can't yet)?** | **Yes — feasible but tight**, if the 9 launch blockers in §4 are done by 30 Dec. The two biggest risks are **the first-ever deployment** and **the move to a production database**; both have fallbacks. |
| **Recommendation** | **Go for a private beta on 1 Jan.** Call it a beta, tell families it is a beta, keep it invite-only. Open to the public only after the Gate-2 items (§8). If the Dec 30 go/no-go fails, the fallback is **15 Jan**. The original public launch date (12 Apr 2027) still stands. |

Why a beta is the right call: a beta lets real people use RahatCare — real caregivers, real families, the AED 499 plan — while we still operate it by hand. It protects elders (staffed SOS, small numbers), protects the brand, and gives you real feedback before you spend on marketing.

## 2. Where we are today (18 Dec)
**Built, reviewed and merged by you:** the full app (elders, families, caregivers, admin); India (₹) and UAE (AED) prices; the AED 499 family care plan; SOS, daily "I'm OK", medicines, "caregiver arrived" with selfie, health card, women-only and favourite caregiver; the premium redesign for every screen; security and privacy work (role checks, no personal details before a caregiver accepts, httpOnly logins, rate limits, immediate sign-out when a caregiver is revoked); 303 automated tests; Codespaces demo.
**Waiting for you / in progress:** PR #16 (test change), CR-039 front pages (3 pages), CR-038 phone numbers and emergency contacts, CR-040 login bug fix (found: a failed renewal could sign a user out of every device).
**Never done yet (the real gap to "live"):**
- The app has **never been deployed to a real server**; the Docker image has **never been built** (no Docker in our working environment) — CI will do it.
- **Database:** SQLite only. Fine for the demo, not for real families' data. DEPLOY.md already says "move to a managed database first".
- **No way to create the first admin in production** (admin accounts only exist in demo mode) — a small but hard blocker.
- **No privacy policy, terms of use or caregiver agreement** (the footer has no such links on purpose).
- **No backups, monitoring or alerts.** No on-call process.
- **No alerts to people** (SMS/WhatsApp): families must be called by hand.
- No phone-code login, caregiver document upload, online payments, other languages. UAE home care needs a licensed partner (not before Q3 2027).

## 3. What "beta on 1 Jan" means (scope)
- **Who:** invite-only. ~10–15 families in **Pune** (elders and/or their children) + a few **UAE families on the AED 499 plan** (care delivered in India). ~8 **verified caregivers** in Pune (nurse, attendant, companion, physio).
- **Not included in beta:** public sign-up promotion, UAE home care, online payment, automatic SMS/WhatsApp, phone-code login.
- **How we cover the gaps by hand:** payments by UPI/bank transfer, recorded by admin (the app already records plan payments); caregivers verified by your team (ID + police verification, documents kept in a restricted folder); **alerts by people**: your team watches the admin dashboard and phones families.
- **Service hours** must be stated in the app and to families (e.g. **SOS desk staffed 7:00–22:00 IST**). Outside hours the SOS dialog shows the emergency numbers (112 / 998) first. *(Small text change; needs your hours.)*

## 4. Launch blockers (must be done by 30 Dec)
| # | Blocker | Owner | Effort | Notes |
|---|---|---|---|---|
| B1 | **Hosting + automatic deploy**: Azure resource group, app service/container, custom domain + HTTPS, staging and production, GitHub Actions build/deploy, secrets in Key Vault | Developer + **Sumit (Azure account, domain)** | 2–3 d | Never done before; the Docker image has never been built. |
| B2 | **Production database: PostgreSQL** (managed): switch the data layer, regenerate migrations, fix SQLite-only code (a few raw SQL steps and the booking/plan locking), test on PostgreSQL | Developer | 4–6 d | **Riskiest item.** Decision point **Tue 22 Dec**; if not green by **Thu 24 Dec**, fall back to SQLite on a single VM's local disk with WAL + nightly backup — **beta only** (≤ 15 families), move to PostgreSQL in January. |
| B3 | **CR-040** login-renewal fix merged (already in progress) | Developer | 1–2 d | A beta user must not be signed out of every device by a lock error. |
| B4 | **Production config + first admin**: demo mode off, no demo users, a one-time secure admin-creation step, forwarded-headers (CR-012) configured, security headers (HSTS, CSP, no sniffing/framing), CORS locked, friendly error pages, logs without personal data | Developer | 2 d | |
| B5 | **Backups and monitoring**: nightly backup to separate storage, a **restore drill**, uptime check on /api/health, email/WhatsApp alert on errors, log retention | Developer + PM | 1–2 d | |
| B6 | **Legal pages**: Privacy Policy, Terms of Use, caregiver agreement, consent wording (v1 → lawyer-reviewed) linked in footer and sign-up | PM drafts, **Sumit's lawyer reviews** | 1 d + review | India DPDP Act; UAE PDPL; health-data points. |
| B7 | **Operations ready**: on-call roster for SOS (service hours), written runbook (SOS, outage, data incident), support phone/WhatsApp, caregiver verification checklist, payment procedure, call-back targets | **Sumit + PM** | 3 d | The real bottleneck is people, not code. |
| B8 | **Security check**: automatic web scan, dependency audit, secrets review, fix anything high/critical | Reviewer + Developer | 2 d | External penetration test comes before the public launch. |
| B9 | **Dress rehearsal on staging** (26–28 Dec): friends-and-family run through sign-up, booking, SOS drill, plan activation, backup restore; fix bugs | All | 2–3 d | |
| — | Merge pending PRs (#16, CR-038, CR-039, CR-040) | **Sumit** | — | Needed before staging. |

**Can wait until after the beta:** SMS/WhatsApp alerts (plan ready, needs Meta paperwork — start now), phone-code login (OTP), caregiver document upload, online payments, Hindi/Marathi/Arabic, sound alerts, UAE home care, installable phone app.

## 5. Day-by-day plan
| Date | Sumit | Team |
|---|---|---|
| **Fri 18 Dec** | Create **Azure account** (company card) and give the developer access; choose the **domain** (check availability + trademark for "RahatCare" in India/UAE); name the **ops owner**; start legal drafting with your lawyer | Finish reviews of CR-038/039; CR-040 fix; PM drafts legal pages, runbook, checklist |
| **Sat 19 – Sun 20** | Merge PRs #16, CR-039, CR-038 as they arrive; send **cohort list** (15 families, 8 caregivers); start caregiver verification | B1 start: Azure resources, pipeline skeleton; B2 start: PostgreSQL support |
| **Mon 21 Dec** | Confirm service hours and SOS roster; first caregivers verified | B1 staging deploy of the current app (first time it runs on a real server); B4 config |
| **Tue 22 Dec** | **Decision point:** PostgreSQL on track? | B2 first green test run on PostgreSQL |
| **Wed 23 – Thu 24** | Legal text to lawyer; consent wording; ops dry-run of an SOS call | **Thu 24: B2 must be green, else fallback**; B5 backups + monitoring |
| **Fri 25 Dec** | (holiday) | Light day: security scan runs, fixes queued |
| **Sat 26 – Sun 27** | **Rehearsal with 5–6 friends/family** on staging | B8 scan fixes; B9 bug fixing |
| **Mon 28 Dec** | Sign off legal pages; confirm cohort; onboard caregivers into the app | Production deploy (empty), smoke tests, create admin accounts |
| **Tue 29 Dec** | Verified caregivers loaded; first families get invitations (not yet active) | Final fixes, restore drill on production backup |
| **Wed 30 Dec** | **Go / No-go meeting** (§7) | Freeze |
| **Thu 31 Dec** | Ops team briefed; phones ready | Rollback rehearsal; monitoring watched |
| **Fri 1 Jan** | **Private beta opens** (invite links go out in the morning) | Team on watch; daily review with you |

## 6. What I need from you (with dates)
1. **By Fri 18 Dec:** Azure account + access; domain name; **who owns operations**.
2. **By Sat 19 Dec:** the **cohort** (15 families, ideally 5 UAE families on the AED 499 plan; 8 Pune caregivers); your **lawyer's** contact; **service hours** for SOS.
3. **By Mon 21 Dec:** approvals for the change requests below (I will send each as a proposal):
   - CR-042 Hosting + deploy pipeline · CR-043 PostgreSQL · CR-044 Production config + first admin + security headers · CR-045 Backups + monitoring · CR-046 Legal pages and consent · CR-047 Service-hours text in SOS.
4. **Meta/WhatsApp paperwork** (company details, 2 numbers) — not needed for the beta, but it takes 1–3 weeks, so start now if you want alerts in February.
5. **Beta rules** you agree to: invite-only, ≤ 15 families, "beta" wording, payments by hand, SOS desk staffed in stated hours.

## 7. Go / No-go checklist (Wed 30 Dec)
**All must be YES:** staging and production both run the same build · login-renewal bug fixed · data on the managed database (or the approved fallback) · a **restore from backup was tested** · demo mode off and no demo accounts in production · first admin created securely · privacy policy, terms and consent wording live · security scan: no high/critical open · SOS roster staffed for the stated hours and **one real SOS drill done** · ≥ 8 caregivers verified and loaded · cohort invited · monitoring alert received on your phone in a test · rollback rehearsed.
**If any is NO:** do not open on 1 Jan; open on **15 Jan** (or the day the list is green). A late, safe beta beats an early, unsafe one.

## 8. After the beta
- **Gate 2 (mid-Feb, before any public marketing):** SMS/WhatsApp alerts, phone-code login, caregiver document upload, external penetration test, lawyer-approved terms, 4 weeks of beta data (visits on time ≥ 85%, SOS answered < 5 min, ratings ≥ 4.3★).
- **Public launch:** keep **12 Apr 2027** (original plan) or pull forward to March if Gate 2 is green.
- **UAE home care:** after a licensed partner is signed (target Q3 2027).

## 9. Risks (and what we do)
| Risk | Why it matters | What we do |
|---|---|---|
| First deployment fails or drags | Never run on a real server | Start B1 on 19 Dec; staging by 21 Dec |
| PostgreSQL port slips | Biggest code change | Decision points 22 and 24 Dec; fallback to a single VM with SQLite+WAL for the beta only |
| **Azure account / domain late** | Everything depends on it | Needed **today**; a slip of more than 3 days moves the date to 15 Jan |
| **Not enough verified caregivers** | Families get no visit; they lose trust | 8 verified before opening; invite families only up to caregiver capacity |
| **SOS nobody answers** | Safety and reputation | Roster, drill, stated hours, emergency numbers first outside hours |
| Legal documents late | We would collect personal data without a policy | Hard blocker (B6); interim plain-language drafts to the lawyer by 21 Dec |
| Our tooling usage limits | Cost us several hours this week | Work is split across agents and models; review sequence is planned with buffer |
| A serious bug found at rehearsal | Little time left | Rehearsal on 26–27 Dec, buffer 28–31 Dec |

## 10. Indicative monthly cost (verify in the Azure calculator)
App service (B1) ≈ US$13 · managed PostgreSQL (Burstable, small) ≈ US$15–30 · backups/storage ≈ US$2–5 · monitoring ≈ US$0–10 · Key Vault ≈ US$1–3 · domain ≈ ₹1,000–1,500 / year. **Total ≈ US$35–60 a month (about ₹3,000–5,000 / AED 130–220).** Plus messaging later (₹3,000–8,000 for a pilot, see the notifications plan).
