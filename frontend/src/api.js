const BASE = import.meta.env.VITE_API_URL ?? ''

// CR-009: the login session lives in httpOnly cookies set by the server; this code never sees or stores a token.
// Every request sends this header; the server refuses cookie-authenticated changes without it (CSRF protection).
const CSRF_HEADER = { 'X-Requested-With': 'RahatCare' }
const NO_REFRESH = ['/auth/login', '/auth/register', '/auth/refresh', '/auth/logout']

let onSessionExpired = () => {}
/** Called by AuthProvider: what to do when the session cannot be renewed (log out, go to /login). */
export function setSessionExpiredHandler(fn) { onSessionExpired = fn }

// CR-015: tabs share the login cookies. To avoid two tabs renewing at the same moment, renewals take a browser-wide
// lock (Web Locks API, where available), and a tab that waited checks whether another tab renewed a moment ago; if so it
// just retries with the cookies that tab received. Only a timestamp is kept in localStorage — never a token.
// (The server also tolerates the rare double renewal for 30 seconds, so this is a nicety, not a requirement.)
const LAST_RENEWAL_KEY = 'rahatcare.sessionRenewedAt'
const RECENT_RENEWAL_MS = 5000
const withRefreshLock = fn => (navigator.locks?.request ? navigator.locks.request('rahatcare-session-refresh', fn) : fn())
// Browser storage can be blocked (privacy settings, some private modes) and then throws: tab coordination is skipped,
// but the renewal itself still happens.
function lastRenewal() {
  try { return Number(localStorage.getItem(LAST_RENEWAL_KEY) ?? 0) || 0 } catch { return 0 }
}
function rememberRenewal() {
  try { localStorage.setItem(LAST_RENEWAL_KEY, String(Date.now())) } catch { /* storage blocked: nothing to share */ }
}

let refreshing = null
const RETRY_DELAY_MS = 400
const wait = ms => new Promise(r => setTimeout(r, ms))
/**
 * One renewal attempt: 'ok', 'expired' (the server said the session is over: 401/403 — or another 4xx) or
 * 'unavailable' (a server error or no network: the session may well still be fine).
 */
async function renewOnce() {
  try {
    const r = await fetch(`${BASE}/api/auth/refresh`, { method: 'POST', credentials: 'include', headers: CSRF_HEADER })
    return r.ok ? 'ok' : r.status >= 500 ? 'unavailable' : 'expired'
  } catch { return 'unavailable' }
}
/**
 * One refresh at a time, shared by all requests (and tabs) that got a 401 together. Resolves to 'ok' | 'expired' |
 * 'unavailable'. CR-040: a server error or network error is retried ONCE after a short pause (inside the same lock, so
 * tabs don't stampede); only a real "session over" answer counts as logged out.
 */
function refreshSession() {
  refreshing ??= withRefreshLock(async () => {
    if (Date.now() - lastRenewal() < RECENT_RENEWAL_MS) return 'ok' // another tab just renewed the shared cookies
    let result = await renewOnce()
    if (result === 'unavailable') { await wait(RETRY_DELAY_MS); result = await renewOnce() }
    if (result === 'ok') rememberRenewal()
    return result
  }).catch(() => 'unavailable').finally(() => { refreshing = null })
  return refreshing
}

/** CR-040: the renewal failed for a technical reason — keep the session, tell the person to try again. */
function unavailableError() {
  const err = new Error('Something went wrong, please try again.')
  err.status = 503
  err.unavailable = true
  return err
}

function send(path, method, body) {
  // CR-031: a FormData body (photo upload) is sent as multipart; the browser sets its Content-Type.
  const isForm = typeof FormData !== 'undefined' && body instanceof FormData
  return fetch(`${BASE}/api${path}`, {
    method,
    credentials: 'include',
    headers: isForm ? { ...CSRF_HEADER } : { 'Content-Type': 'application/json', ...CSRF_HEADER },
    body: isForm ? body : body ? JSON.stringify(body) : undefined,
  })
}

/**
 * @param {{ method?: string, body?: unknown, quiet401?: boolean }} options
 *   quiet401: a 401 just throws (used for the startup "who am I" check) instead of logging out.
 */
export async function api(path, { method = 'GET', body, quiet401 = false } = {}) {
  let res = await send(path, method, body)
  if (res.status === 401 && !NO_REFRESH.includes(path)) {
    const renewal = await refreshSession()
    if (renewal === 'unavailable') throw unavailableError() // CR-040: not logged out
    if (renewal === 'ok') res = await send(path, method, body)
    if (res.status === 401 && !quiet401) onSessionExpired()
  }
  const text = await res.text()
  // CR-035: a few endpoints answer with plain text (e.g. "EscalatedToSos"); keep it as text instead of failing.
  let data = null
  try { data = text ? JSON.parse(text) : null } catch { data = text }
  if (!res.ok) {
    const msg = data?.detail || (data?.errors && Object.values(data.errors).flat().join(' ')) || data?.title || 'Something went wrong'
    const err = new Error(msg)
    err.status = res.status
    throw err
  }
  return data
}

/**
 * Batch B review: a binary response (e.g. the arrival selfie) as a Blob — through the same path as api(), so the API
 * base URL (VITE_API_URL) is respected and an expired session is renewed once on 401.
 */
export async function apiBlob(path) {
  let res = await send(path, 'GET')
  if (res.status === 401) {
    const renewal = await refreshSession()
    if (renewal === 'unavailable') throw unavailableError() // CR-040: not logged out
    if (renewal === 'ok') res = await send(path, 'GET')
    if (res.status === 401) onSessionExpired()
  }
  if (!res.ok) {
    const err = new Error(res.status === 404 ? 'The photo is no longer available (photos are deleted after 30 days).' : 'Could not load the photo')
    err.status = res.status
    throw err
  }
  return res.blob()
}

// CR-033: + Physiotherapy (its own caregiver skill)
export const CATEGORY_LABEL = { Bathing: 'Bathing', Nursing: 'Nursing', HelpingHand: 'Helping Hand', Physiotherapy: 'Physiotherapy' }
export const CATEGORY_ICON = { Bathing: '🛁', Nursing: '🩺', HelpingHand: '🤝', Physiotherapy: '🦵' }
// CR-032: caregiver gender (asked at sign-up, used only for "women caregivers only" visits)
export const GENDERS = { Female: 'Female', Male: 'Male', PreferNotToSay: 'Prefer not to say' }

// ---------- CR-024: times in the visit's (elder's) local time, never the browser's ----------
// One place for the country -> time zone mapping on the frontend (the backend's is CareCalendar, CR-014; same labels).
// The fixed `offset` must always match `tz`: correct because neither India nor the UAE uses daylight saving. A country
// with daylight saving would need its offset worked out per date (e.g. via Intl) instead of a fixed value.
export const TIME_ZONES = {
  India: { tz: 'Asia/Kolkata', label: 'IST', offset: '+05:30' },
  UAE: { tz: 'Asia/Dubai', label: 'GST', offset: '+04:00' },
}
// CR-024 review: an empty or unknown country shows UTC, labelled "UTC" (as the backend's CareCalendar does) — never a
// silent guess of IST.
const UTC_ZONE = { tz: 'UTC', label: 'UTC', offset: '+00:00' }
const zoneOf = country => TIME_ZONES[country] ?? UTC_ZONE

/** CR-034: the current local hour (0–23) and date "yyyy-mm-dd" in the country's zone. */
export function localNow(country) {
  const tz = zoneOf(country).tz
  const now = new Date()
  const hour = Number(new Intl.DateTimeFormat('en-GB', { hour: '2-digit', hour12: false, timeZone: tz }).format(now)) % 24
  const minute = Number(new Intl.DateTimeFormat('en-GB', { minute: '2-digit', timeZone: tz }).format(now))
  return { hour, minute, date: now.toLocaleDateString('en-CA', { timeZone: tz }) }
}

/** "Good morning" / "Good afternoon" / "Good evening" in the elder's local time. */
export function greetingFor(country) {
  const { hour } = localNow(country)
  return hour < 12 ? 'Good morning' : hour < 17 ? 'Good afternoon' : 'Good evening'
}

/** Today's date in words, in the country's zone, e.g. "Wednesday, 16 December". */
export const todayInWords = country =>
  new Date().toLocaleDateString(undefined, { weekday: 'long', day: 'numeric', month: 'long', timeZone: zoneOf(country).tz })

/** "yyyy-mm-dd" + n days (calendar arithmetic, no time zone involved). */
export function addDays(date, n) {
  const d = new Date(`${date}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + n)
  return d.toISOString().slice(0, 10)
}

/** A phone number inside free text such as "Ravi (son) 9000000099", for a tel: link (null if none). */
export function phoneIn(text) {
  const m = (text ?? '').match(/\+?\d[\d\s-]{6,}\d/)
  return m ? m[0].replace(/[\s-]/g, '') : null
}
/** True when we know the country's time zone (needed before a visit time can be entered). */
export const hasTimeZone = country => Object.hasOwn(TIME_ZONES, country ?? '')

/** A UTC instant from the API (with or without a trailing Z). */
export const parseUtc = iso => new Date(iso.endsWith('Z') || /[+-]\d\d:\d\d$/.test(iso) ? iso : iso + 'Z')

/** e.g. "Sat, 12 Dec, 21:00 IST": the time in the country's zone, with its label, whatever the browser's zone is. */
export function formatDate(iso, country) {
  const zone = zoneOf(country)
  return parseUtc(iso).toLocaleString(undefined, {
    weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', timeZone: zone.tz,
  }) + ` ${zone.label}`
}

/** "Pune time, IST" — the label for time fields and lists (city optional). */
export const zoneLabel = (country, city) => `${city ? `${city} time, ` : ''}${zoneOf(country).label}`

/**
 * A datetime-local value ("2026-12-12T21:00"), meant as wall-clock time in the country, to an ISO string with that
 * country's offset ("2026-12-12T21:00:00+05:30"). The API stores the exact instant (CR-006 requires the offset).
 */
export function zonedToIso(localValue, country) {
  // Entering a time for an unknown country is refused rather than guessed (the booking form blocks it first).
  if (!hasTimeZone(country)) throw new Error('We could not tell which country this visit is in, so we cannot set its time. Please contact us.')
  return `${localValue.length === 16 ? `${localValue}:00` : localValue}${TIME_ZONES[country].offset}`
}

/** Tomorrow at 10:00 in the country's zone, as a datetime-local value. */
export function defaultVisitTime(country) {
  // Today's date in that zone (en-CA gives YYYY-MM-DD), then add one day.
  const today = new Date().toLocaleDateString('en-CA', { timeZone: zoneOf(country).tz })
  const d = new Date(`${today}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + 1)
  return `${d.toISOString().slice(0, 10)}T10:00`
}

/** A month name in the country's zone, e.g. "December 2026" for a period starting 1 Dec 00:00 IST. */
export const formatMonth = (iso, country) =>
  parseUtc(iso).toLocaleString(undefined, { month: 'long', year: 'numeric', timeZone: zoneOf(country).tz })
// CR-018: every amount from the API comes as { amount, currency }. INR is shown as ₹ (Indian digit grouping), AED as "AED".
const FORMATTERS = {
  INR: new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }),
  AED: new Intl.NumberFormat('en-AE', { style: 'currency', currency: 'AED', currencyDisplay: 'code', maximumFractionDigits: 0 }),
}
export const money = m => (m ? (FORMATTERS[m.currency]?.format(m.amount) ?? `${m.currency} ${m.amount}`) : '')
/** CR-019: what a booking costs the elder / family — plan visits are "Included in plan" (no charge). */
export const priceText = b => (b.coveredByPlan ? 'Included in plan (no charge)' : money(b.price))
/** CR-019 review: the last paid day of a plan; the server's period end is exclusive (midnight in the parent's country). */
export const paidUntil = (endIso, country) =>
  new Date(parseUtc(endIso).getTime() - 1).toLocaleDateString(undefined,
    { day: 'numeric', month: 'long', year: 'numeric', timeZone: zoneOf(country).tz }) + ` (${zoneOf(country).label})`
/** The service price in the given currency (services carry one price per market). */
export const priceIn = (service, currency) => service.prices.find(p => p.currency === currency)
/** Adds up amounts per currency, e.g. caregiver earnings: [{ amount, currency }, ...]. Never mixes currencies. */
export function totalsByCurrency(items) {
  const totals = {}
  for (const m of items) totals[m.currency] = (totals[m.currency] ?? 0) + m.amount
  return Object.entries(totals).map(([currency, amount]) => ({ currency, amount }))
}

export const COUNTRIES = { India: { label: '🇮🇳 India', currency: 'INR' }, UAE: { label: '🇦🇪 UAE', currency: 'AED' } }

// ---------- CR-027 / CR-028 / CR-029 ----------

export const BLOOD_GROUPS = {
  Unknown: "Don't know", APositive: 'A+', ANegative: 'A−', BPositive: 'B+', BNegative: 'B−',
  ABPositive: 'AB+', ABNegative: 'AB−', OPositive: 'O+', ONegative: 'O−',
}
export const CALLBACK_REASONS = { BookVisit: 'Book a visit', Question: 'A question', Other: 'Something else' }
/** CR-028: WhatsApp chat link. The greeting has no personal data in it (it ends up in the URL). */
export const whatsAppLink = digits =>
  `https://wa.me/${digits}?text=${encodeURIComponent('Hello RahatCare, I would like some help with care at home.')}`
export const firstName = name => (name ?? '').split(' ')[0]

/** Batch A review: "today" / "yesterday" / "Sat 12 Dec" for a local date "yyyy-MM-dd" in the country's zone. */
export function dayLabel(localDate, country) {
  const tz = (TIME_ZONES[country] ?? { tz: 'UTC' }).tz
  const today = new Date().toLocaleDateString('en-CA', { timeZone: tz })
  const d = new Date(`${localDate}T00:00:00Z`)
  const diff = Math.round((new Date(`${today}T00:00:00Z`) - d) / 86400000)
  if (diff === 0) return 'today'
  if (diff === 1) return 'yesterday'
  return d.toLocaleDateString(undefined, { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' })
}

// ---------- CR-030 / CR-031 ----------

export const WITH_FOOD = { Any: 'Any time', BeforeFood: 'Before food', AfterFood: 'After food' }
/** Local time "HH:mm" (from the API) with the zone label, e.g. "20:00 IST". */
export const timeWithZone = (hhmm, country) => `${hhmm} ${(TIME_ZONES[country] ?? { label: 'UTC' }).label}`
/** Only the time of a UTC instant in the country's zone, e.g. "10:02 IST". */
export function timeOnly(iso, country) {
  const zone = TIME_ZONES[country] ?? { tz: 'UTC', label: 'UTC' }
  return parseUtc(iso).toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit', timeZone: zone.tz }) + ` ${zone.label}`
}

/**
 * CR-031: shrinks a camera photo in the browser to at most `max` px on its longer side and re-encodes it as JPEG
 * (this also drops the original file's metadata, e.g. GPS tags). Returns a Blob.
 */
export async function resizePhoto(file, max = 800, quality = 0.8) {
  const bitmap = await createImageBitmap(file)
  const scale = Math.min(1, max / Math.max(bitmap.width, bitmap.height))
  const canvas = document.createElement('canvas')
  canvas.width = Math.round(bitmap.width * scale)
  canvas.height = Math.round(bitmap.height * scale)
  canvas.getContext('2d').drawImage(bitmap, 0, 0, canvas.width, canvas.height)
  return await new Promise((resolve, reject) => canvas.toBlob(b => (b ? resolve(b) : reject(new Error('Could not read the photo'))), 'image/jpeg', quality))
}

/** CR-031: the browser's location if the caregiver allows it (null otherwise; never blocks the check-in). */
export const currentPosition = () => new Promise(resolve => {
  if (!navigator.geolocation) return resolve(null)
  navigator.geolocation.getCurrentPosition(
    p => resolve({ latitude: p.coords.latitude, longitude: p.coords.longitude, accuracy: p.coords.accuracy }),
    () => resolve(null), { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 })
})
