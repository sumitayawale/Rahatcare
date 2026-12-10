# Status — 10 Dec 2026

**Phase:** 0 → 1 (app is demo-ready; preparing demos)
**Code:** github.com/sumitayawale/rahatcare (private), branch `main`

**Done today** (all approved by Sumit, reviewed, merged)
- MVP: .NET 8 API + React; elder, caregiver and admin flows; SOS
- CR-001…CR-009: security & privacy fixes, no double booking, start-time window, UTC times, login limits, accessibility, httpOnly cookie login
- CR-010: safe database upgrades (EF migrations)
- CR-013: structured address; caregivers see only "Locality, City" before accepting
- CR-018: **RahatCare** brand; India (₹) and UAE (AED) with Sumit's approved prices; demo users in Pune and Dubai
- CR-020: app packaged as one deployable (Dockerfile + Azure guide); not deployed
- 135 automated tests passing

**Decisions / inputs needed from Sumit**
1. Azure account for the shareable demo link, then a separate go-ahead to deploy
2. Who to demo to (8–12 people: nurses, caregivers, agency owners, families in India and UAE)
3. Proposed, not approved: CR-011, CR-012, CR-014, CR-015, CR-016, CR-017, CR-019 (UAE families → parents in India plan)
4. Before public launch: trademark/domain check for "RahatCare"; UAE licensing (DHA/DOH) legal advice
