# RahatCare — Notifications plan (SMS, WhatsApp, calls)

**For:** Sumit (Founder & CEO) · **Prepared by:** Project Manager agent · **Date:** 17 Dec 2026 · **Change request:** CR-037 (document only — nothing is built until you approve a follow-up CR)

> **How sure are the numbers?** Prices below come from provider and aggregator web pages that **disagree with each other** and change often (Meta changed WhatsApp pricing in July 2025 and again in 2026). Treat every price as **indicative**. Final prices come from written quotes — step 1 of the rollout.

---

## 1. Why this matters
Today, alerts only appear **inside the app**. Missed check-ins, missed medicines, SOS and "caregiver arrived" are only seen if someone has the admin dashboard or the family page open. The SOS dialog even promises "our care team will call you back". Real alerts fix this for **families abroad** (who will not be watching the app) and for **your team** (who cannot watch a screen all day and night).

## 2. What to send, to whom
| Event | Who gets it | How urgent | Message (example — no health details) |
|---|---|---|---|
| **SOS raised** | Team on call **and** family / emergency contact | Immediate, escalate if no answer | "Kamala pressed SOS at 3:50 pm IST. Our team is responding. Open RahatCare for details." |
| **Missed daily check-in** | Family; team after a delay | High | "Kamala has not checked in today (due by 11:00 IST)." |
| **Missed medicine** | Family (digest if several); team (already on the admin list) | Medium | "Please check on Kamala in RahatCare." *(neutral on purpose — see privacy rule)* |
| **Caregiver arrived / visit finished** | Family (and elder if they want) | Normal | "Anita arrived at 10:02 IST." / "The visit is finished." |
| **Booking confirmed, caregiver assigned, 1-hour reminder** | Elder / family; caregiver | Normal | "Your visit is booked for tomorrow 10:00." |
| **New job for you** | Matching caregivers | Normal | "A new Bathing job in Kothrud, Pune." |
| **Plan payment due / renewal** | Family (UAE) | Normal | "Shabana's plan is paid until 31 Dec." |
| **Call-back request** | Team | High | "Kamala asked for a call-back." |
| **Booking cancelled / caregiver released a job** | Elder / family; team | Normal–High | "The visit on 17 Dec 10:00 IST was cancelled." |
| **Caregiver verified** | Caregiver | Normal | "You are verified — you can now take jobs." |
| **Plan requested (waiting for payment)** | Team | Normal | "Omar requested the Parents in India plan." |
| **Daily summary** | Team (email) | Low | Counts and open items |
| **Login code (OTP)** — January | Anyone logging in | Immediate | "Your RahatCare code is 123456" |

**Privacy rule (important):** messages carry **a first name, the event and a link to the app — never conditions, medicines, allergies or addresses, and nothing that hints at health** (so "Please check on Kamala", not "her medicine is overdue"). Details stay behind login. **Times always name the visit's zone** ("11:00 IST" / "GST") — the CR-024 lesson for families abroad; quiet hours apply in the **recipient's** zone (never to SOS). Messages to families and emergency contacts need **consent recorded at sign-up** (who, when, which channel).

**Governance note:** sending any message means giving **a name and a phone number to an outside company** (Meta and the provider). Our rules say personal data goes to third parties only with **Sumit's explicit approval** — see decision 8 in §7.

## 3. Channels
| Channel | Best for | Pros | Watch out for |
|---|---|---|---|
| **WhatsApp** | Families (India and abroad), most alerts | Everyone uses it; rich messages; delivery receipts | Meta business verification (days to weeks); **pre-approved templates**; per-message cost; the family must have WhatsApp |
| **SMS** | Fallback, OTP, caregivers without data | Works on any phone | **India:** DLT registration is mandatory. **UAE:** sender-ID rules are in flux (see §4) |
| **Voice call (automatic)** | SOS escalation to your on-call person and the emergency contact | Hard to ignore | Needs an "acknowledge" step so it stops; cost per minute |
| **In-app / web push** | Caregivers, team | Free | Phones must allow notifications; not reliable alone |
| **Email** | Receipts, daily summary | Cheap | Slow for alerts |

**Recommended mix:** **WhatsApp first**, **SMS** as the automatic fallback if WhatsApp is not delivered, **voice call** only for SOS escalation, email for summaries.

## 4. Providers and indicative costs
*(Sources at the bottom. Verify before budgeting.)*

**WhatsApp Business Platform (via Meta)**
- Since **1 July 2025** Meta charges **per message** (not per conversation). Rates depend on the message type (utility, authentication, marketing), the **country**, and volume. Our alerts are **utility** messages. Exact rate cards change — Meta says updates take effect with notice; one change was announced for **1 Oct 2026**.
- **Indicative:** **India** utility ≈ **₹0.15–1.10** per message (sources vary). **UAE** utility ≈ **AED 0.04–0.06** per message (several sites quote ~0.0576; some quote lower). On top: the **provider's (BSP) fee** and VAT/GST.
- Some sources say messages inside a 24-hour reply window were free until Oct 2026 and are now billable — not confirmed by Meta's own page, so **assume they cost money**.

**SMS**
- **India (DLT):** every business SMS must use a registered **sender ID and pre-approved templates** under TRAI's DLT system. Indicative one-off/yearly registration costs ₹0 to a few thousand (headers ≈ ₹590/year on some platforms; operators' fees differ). Indicative price: **₹0.16–0.25 per SMS** + 18% GST (MSG91's published tiers, per aggregator pages).
- **UAE:** the picture is **unclear and changing**. Twilio says **new alphanumeric sender-ID registrations are on hold**; Plivo says only **OTP** traffic is supported until TDRA publishes new rules; other providers say registration is open (10–15 business days). Indicative price: **US$0.015–0.11 per SMS** depending on provider. **Conclusion: in the UAE, plan WhatsApp-first and treat SMS as a bonus.**

**Voice calls**
- **India:** Exotel (India-focused, handles DLT) ≈ **₹0.8–1.0/min** outbound; Twilio ≈ **₹1.2–1.5/min** (both unverified, competitor-written comparisons).
- We would only call for SOS escalation: a few calls per month at most.

**Platforms that bundle channels** (one contract for WhatsApp + SMS + voice): Twilio, Infobip, Gupshup, Unifonic (UAE-focused), MSG91 (India SMS/WhatsApp). Choosing one provider for everything is **simpler**; choosing the cheapest per country is **cheaper but more work**.

### What it costs us (rough)
Assume about **3 alerts per family per day**, i.e. ~90 messages a month:
| Scale | Messages / month | Likely monthly cost |
|---|---|---|
| Pilot: 30 families | ~2,700 | **₹3,000 – 8,000** (AED 130 – 350) incl. provider fees |
| 500 families | ~45,000 | **₹40,000 – 1,20,000** (AED 1,700 – 5,000) |
- Per family: roughly **₹30–150 a month (AED 1–6)**. For a family on the AED 499 plan that is **under 2% of the price**; families without the plan pay for their own visits, so the share is higher — still small. Cost is not the obstacle; **setup time and approvals are**.

## 5. How we would build it (for the developer)
0. **Before anything else — usable phone numbers.** Today `User.Phone` is stored as typed (e.g. "9000000002", no country code) and the emergency contact is **free text** ("Ravi (son) 9000000099"). Messages need **international-format (E.164) numbers** and a **structured emergency contact** (name, relationship, number, **their own consent**). This is a small CR on its own and comes first (step N0).
1. **Outbox table** `Notification` (event, recipient, channel, template, language, status, attempts, timestamps) — the app writes a row **in the same database transaction** as the event (no lost alerts). Note: booking state changes currently use single-statement updates, so those paths need an explicit transaction. A **unique key** (event type, elder, local day, recipient, channel) guarantees "send once", because missed events are worked out repeatedly.
2. **Dispatcher** — a background service (like today's 30-day photo cleanup) that sends rows, retries with back-off, falls back WhatsApp → SMS, and records **delivery receipts** from the provider's webhook. With PostgreSQL and more than one server, it must **claim rows safely** (`FOR UPDATE SKIP LOCKED` or a lease). **Receipt webhooks are a public endpoint** — an exception to "every endpoint is role-protected" — so they need signature checks and **Sumit's OK**.
3. **Provider adapters** behind one interface (`INotificationChannel`), so we can switch providers without touching the app.
4. **A scheduler** — today missed check-ins and missed medicines are **worked out only when someone opens a page**. For alerts we need a small background job that checks every minute and writes notifications **once** (de-duplicated).
5. **SOS escalation chain:** WhatsApp + SMS to the on-call team and family at once → an **"I'm on it" acknowledge** button on the admin dashboard → if nobody acknowledges within ~2 minutes, an automatic **voice call** to the on-call person → then to the emergency contact. This needs an **on-call roster** and an `Acknowledged` state on SOS (today it is only open/resolved).
6. **Preferences, consent and limits:** per user: channels, language (with an English fallback), quiet hours (never applied to SOS), a stored consent record, **opt-out ("STOP") handling**, a **per-family daily cap** and a cap on "new job" messages to caregivers. Elders with **no family member** → alerts go to the team. Notification rows (phone numbers, message text) are **kept for a limited time** (suggest 90 days). India Do-Not-Disturb rules differ for promotional vs service messages — we send **service/transactional only**.
7. **Templates** in English first, Hindi/Marathi/Arabic later; templates are pre-approved by Meta (WhatsApp) and DLT (India SMS).
8. **Security & privacy:** provider keys in a secrets store; message content minimised; provider contracts as **data processors**; **UAE health-data rules** may apply to what we store (to be confirmed by the UAE legal advice), so alerts carry no health details; logs never contain message text with personal data.

## 6. Rollout (suggested)
| Step | What | Who | Time |
|---|---|---|---|
| **0. Start the paperwork now** | Meta Business verification, WhatsApp number(s), DLT registration, provider accounts | **Sumit** (needs company documents) | starts now; takes **1–3 weeks** |
| **1. Quotes and bake-off** | Written quotes from 2–3 providers for India + UAE; send test messages | PM + Sumit | 1 week |
| **1b. Phone numbers (N0)** | International-format phone numbers; structured emergency contact with consent | Developer | 1 week |
| **2. Core (N1)** | Outbox, dispatcher, one WhatsApp provider; SOS, missed check-in, "arrived" → family and team; acknowledge button | Developer + Reviewer | 1–2 weeks |
| **3. Escalation (N2)** | SMS fallback (India DLT), voice call escalation, on-call roster | Developer | 1–2 weeks |
| **4. UAE channels (N3)** | Decide UAE SMS route once rules are clear; WhatsApp templates for UAE families | PM + Developer | 1 week |
| **5. Polish (N4)** | Reminders, digests, preferences page, Hindi/Arabic templates | Developer | 1–2 weeks |
Each step is its own change request, reviewed and merged through a pull request by you.

## 7. Decisions needed from you
1. **WhatsApp numbers** — one for India, one for the UAE (new numbers, **not** personal ones; a number used with the WhatsApp Business API may not also work in the normal WhatsApp app — newer setups allow both, so **confirm with the provider**).
2. **Company details** for Meta and DLT: legal name, address, GST/tax number or trade licence, website. (Who is the legal entity in India and in the UAE?)
3. **One provider or best-per-country?** My recommendation: **bake-off between 2 bundled providers** (e.g. Twilio vs Infobip/Gupshup), then decide on quotes and support.
4. **Budget ceiling** per month for the pilot (suggest AED 500 / ₹10,000).
5. **Who is on call for SOS** at night and weekends, and the roster? (Alerts only help if a person answers.)
6. **Consent wording** for families and emergency contacts (I will draft; a lawyer should review — see also the UAE legal advice you are arranging).
7. **Do elders get messages directly** (e.g. "your visit is at 10"), or family only?
8. **Sharing names and phone numbers with the providers** (Meta and the SMS/voice company) is **a new kind of data sharing**. It needs **your explicit approval**, the provider contracts as **data processors**, and (for the UAE) the legal advice you are arranging.
9. **The public webhook** for delivery receipts (a documented exception to "every endpoint is role-protected").

## 8. What we still don't know
- Exact **UAE WhatsApp and SMS prices** and the **UAE sender-ID rules** (on hold per some providers). Confirm with 2 providers.
- Whether emergency **voice calls** are treated differently by Indian "Do Not Disturb" rules — confirm with the provider.
- How long Meta business verification takes for your company (days to weeks).

---
### Sources (checked 17 Dec 2026; mostly provider/aggregator pages — verify)
- Meta: [Pricing on the WhatsApp Business Platform](https://developers.facebook.com/docs/whatsapp/pricing) and [pricing updates](https://developers.secure.facebook.com/docs/whatsapp/pricing/updates-to-pricing)
- India WhatsApp rates: [MyOperator guide](https://myoperator.com/blog/whatsapp-business-api-pricing-india-2026), [QuickReply](https://www.quickreply.ai/whatsapp-automation/whatsapp-business-api-pricing)
- UAE WhatsApp rates: [Whautomate](https://whautomate.com/whatsapp-business-api-pricing-uae), [Sleekflow](https://sleekflow.io/blog/whatsapp-business-price-uae), [Go4WhatsUp](https://go4whatsup.com/uae/whatsapp-business-api-pricing/)
- Free window change: [WATI](https://support.wati.io/en/articles/16954666-whatsapp-business-platform-api-pricing-changes-service-messages-and-click-to-message-ads), [SendPulse](https://sendpulse.com/knowledge-base/chatbot/whatsapp/changes-in-pricing-policy)
- India SMS / DLT: [Plivo DLT](https://www.plivo.com/docs/sms/concepts/dlt-registration-process), [Infobip DLT](https://www.infobip.com/docs/essentials/asia-registration/dlt-registration), [MSG91 pricing (aggregator)](https://getpulsesignal.com/pricing/msg91), [MSG91 charges](https://msg91.com/help/MSG91/what-is-the-charge-per-sms-are-failed-sms-also-charged)
- UAE SMS: [Twilio sender ID (on hold)](https://support.twilio.com/hc/en-us/articles/360046382293-How-to-Register-your-Alphanumeric-Sender-ID-in-UAE), [Unifonic](https://docs.unifonic.com/docs/uae-sender-id-registration-requirements), [D7](https://d7networks.com/sms/uae/sender-id-registration/), [Telerivet on TDRA](https://www.telerivet.com/blog/uae-sms-compliance-tdra-ad-prefix)
- Voice: [Exotel](https://exotel.com/blog/voice-call-api-in-india/), [Twilio India voice](https://www.twilio.com/voice/pricing/in), [Edesy comparison](https://edesy.in/blog/twilio-vs-exotel-india-cost-comparison-2026)
