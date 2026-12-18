# Brief for the lawyer (India and UAE) — private beta, 1 Jan 2027

**Product:** RahatCare connects elders and their families with verified caregivers (bathing, nursing, helping hand, physio, meals) for home visits. Launch markets: India (Pune first) and UAE (families abroad arranging care for parents in India; later UAE home care via a licensed partner). Private invite-only beta: up to 15 families, about 8 caregivers, payments by hand (no online payment yet).

**Company details we need to fill in:** legal name, registered address, GST / trade licence, grievance officer, support contact.

## Data the app holds (verified against the code on 18 Dec 2026; one database today)
- **Account:** name, phone, email, password (BCrypt hash), role (Elder, Family, Caregiver, Admin), country, optional address and pincode (family too). A family member can create a "managed" elder with no email, password or login.
- **Elder (or managed elder):** full address and pincode, **health and mobility "care notes"** (free text, copied into each booking's notes), preference "women caregivers only". **No date of birth, age or gender is stored for elders.**
- **Medical ID ("Health card"):** blood group, allergies, conditions, medicines (free text), doctor's name and phone, **insurance provider and policy number**, notes; plus a structured medicine schedule and a log of doses taken (who marked it, when).
- **Safety records:** emergency contact (name, relation, phone) with consent time, who ticked it and consent version `v1-2026-12`; daily "I'm OK" check-ins (off by default) and who confirmed; SOS alerts with free-text message; call-back requests.
- **Caregiver:** name, phone, **gender** (used only for "women caregivers only" visits), skills, bio/experience text, verification flag set by an admin. Documents are checked offline; none are uploaded.
- **Visits:** bookings, notes, ratings and review text, favourite caregivers, care-plan subscriptions (price, paid months and dates), payout amounts (caregiver share 75%, per currency: INR for India visits, AED for UAE visits).
- **Arrival check-in:** a **selfie** and **GPS coordinates with accuracy**. Hidden photo data (EXIF/GPS/XMP) is stripped. The photo is shown to the managing family member, the elder and admins; **the caregiver cannot view it**. GPS is admin-only. Both are deleted from the live system after 30 days (hourly job). The arrival time stays on the booking.
- **Cookies and browser storage:** two essential login cookies (httpOnly, SameSite=Strict, Secure in production); display preferences (text size, contrast) and a "last renewed" timestamp in the browser's local storage. No analytics, advertising, trackers, third-party scripts or web fonts.
- **Third parties today:** the hosting provider (Azure) stores and processes everything; region undecided (India or UAE under consideration). No email, SMS, WhatsApp or push service receives data: the app sends no messages. An optional WhatsApp link, opened by the user's own click, is hidden until numbers are set.
- **Logs:** the app's own logs hold counts and error types, not names, phones or health details. Hosting-provider technical logs may contain IP addresses (retention to be set).
- **Backups:** manual procedure documented; automated nightly backups come with CR-045. Backups can hold photos older than 30 days unless backup retention is set accordingly.

## Who sees what
- **Before accepting a job**, a caregiver sees only service, time, price and the area (locality and city). The elder's first name is shown only to a caregiver the elder has asked for.
- **After accepting, until the visit is completed or cancelled**, the caregiver sees the elder's **name, phone, full address and pincode, the booking notes (which may include health and mobility notes) and the whole Medical ID** (including insurance details and the doctor's phone), plus that day's medicine schedule. Access ends when the visit ends, is cancelled, or the caregiver releases it.
- **Family members** see everything about the parents they manage, including the arrival photo. **Admins** see everything, including arrival GPS.

## Known gaps today (we want advice on how to close them before real users)
1. **No self-service delete, export or edit of an account.** A request goes to the team and is done by hand in the database. Only arrival photos and GPS are deleted automatically. Everything else is kept indefinitely.
2. **No consent recorded** from a managed elder to the family member storing their health data; no acceptance of the Terms or Privacy Policy at sign-up; no caregiver consent to the selfie and GPS beyond using the app.
3. The consent sentence for the emergency contact and for the family ("agree to receive messages") is **ahead of the product**: the app sends no messages yet. The team phones people.
4. The caregiver sees the full Medical ID after accepting. Do we need to limit it (for example hide insurance details or open it only on the visit day)?
5. Backups and hosting logs may keep data longer than the 30-day photo rule.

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
11. How should we close the gaps listed above (consent for a managed elder, terms acceptance, deletion and export, caregiver access to the Medical ID, backup retention)? What is the minimum before a 15-family beta?
12. Is an SOS desk with limited hours acceptable if the app shows a clear notice and emergency numbers?
