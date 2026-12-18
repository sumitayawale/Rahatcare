# Brief for the lawyer (India and UAE) — private beta, 1 Jan 2027

**Product:** RahatCare connects elders and their families with verified caregivers (bathing, nursing, helping hand, physio, meals) for home visits. Launch markets: India (Pune first) and UAE (families abroad arranging care for parents in India; later UAE home care via a licensed partner). Private invite-only beta: up to 15 families, about 8 caregivers, payments by hand (no online payment yet).

**Company details we need to fill in:** legal name, registered address, GST / trade licence, grievance officer, support contact.

## Data the app holds (all today, in one database)
- Account: name, phone, email, password hash, role (Elder, Family, Caregiver, Admin), country.
- Elder: home address, date of birth/age, gender, health notes, medicines and schedule, medical ID ("Health card": conditions, allergies, blood group, doctor), emergency contact (name, relation, phone, consent record), daily "I'm OK" check-ins, SOS events.
- Caregiver: name, phone, services, verification status (documents are checked offline; no upload yet).
- Visit records: bookings, arrival check-in with **selfie** (EXIF removed, shown to family/admin/elder, not to the caregiver, **deleted after 30 days**), payout amounts (caregiver share 75% of INR value).
- Cookies: login cookies only (httpOnly, SameSite=Strict). No analytics or advertising trackers.
- Third parties today: none receive personal data. Planned later (separate approval): WhatsApp/SMS providers (messages carry no health details).

## Questions
1. India: DPDP Act 2023 — notice, consent (including a family member consenting for a "managed" elder with no login; a caregiver's phone/address handling), data of older persons, children not applicable. Grievance officer wording. Retention periods.
2. UAE: PDPL (Federal Decree-Law 45/2021) and health-data rules — can a UAE family enter and store an elder's health data located in India? Cross-border transfer (data hosted in Azure; which region: India, UAE or EU?).
3. Is health information we store (medicines, allergies) "sensitive" in each country, and what explicit consent text is needed?
4. Is a caregiver an independent contractor or an employee under Indian law (gig/platform rules, Code on Social Security 2020)? Agreement wording; background-check obligations; liability if a caregiver causes harm.
5. Are we offering "nursing" — what licence/registration is needed in Maharashtra? Wording that avoids offering medical treatment ("nurse home visit", "wound care").
6. SOS: we are not an emergency service. Disclaimer wording; our promise is limited to stated service hours.
7. Payment by hand in the beta: any invoicing/GST obligation? Refund wording.
8. Trademark "RahatCare" in India and UAE; domain.
9. Photo (arrival selfie) consent from the caregiver; 30-day deletion adequate?
10. Terms for the AED 499/month "Parents in India" plan (paid offline, then activated by admin).
