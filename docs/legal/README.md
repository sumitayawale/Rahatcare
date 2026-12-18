# RahatCare legal drafts (CR-046) — DRAFTS, NOT LEGAL ADVICE

Prepared by the Project Manager agent for Sumit's lawyer. **Nothing here is reviewed by a lawyer.** Do not publish to real users until a lawyer in India and one for the UAE have reviewed and signed off (go-live plan B6, sign-off Mon 28 Dec).

| File | What |
|---|---|
| `LAWYER_BRIEF.md` | What the product does, what data it holds, questions we need answered |
| `PRIVACY_POLICY_DRAFT.md` | Plain-language privacy policy, written from what the app really does today |
| `TERMS_OF_USE_DRAFT.md` | Terms for elders and families (beta) |
| `CAREGIVER_AGREEMENT_DRAFT.md` | Terms for caregivers (independent, verified) |

Placeholders in `[SQUARE BRACKETS]` need Sumit's input (company legal name, address, grievance officer, contact details, service hours).
Consent sentences already in the app are in `backend/ElderCare.Api/Services/ConsentTexts.cs` (version `v1-2026-12`); a reviewed v2 replaces them and the version id is stored with every consent record.

## Verification (18 Dec 2026)
The brief and drafts were checked against the code by the reviewer. Corrected: no elder age/gender is stored; caregivers see the full Medical ID, address, phone and notes after accepting; arrival GPS and insurance data are stored; no delete/export exists; no messages are sent yet; Azure hosts the data. Still open: backup retention (CR-045), hosting region (CR-042/043), SOS hours (CR-047), policy gaps listed in `LAWYER_BRIEF.md` ("Known gaps today").
