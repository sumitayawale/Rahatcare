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
/** One refresh at a time, shared by all requests (and tabs) that got a 401 together. */
function refreshSession() {
  refreshing ??= withRefreshLock(async () => {
    if (Date.now() - lastRenewal() < RECENT_RENEWAL_MS) return true // another tab just renewed the shared cookies
    const ok = await fetch(`${BASE}/api/auth/refresh`, { method: 'POST', credentials: 'include', headers: CSRF_HEADER })
      .then(r => r.ok)
      .catch(() => false)
    if (ok) rememberRenewal()
    return ok
  }).catch(() => false).finally(() => { refreshing = null })
  return refreshing
}

function send(path, method, body) {
  return fetch(`${BASE}/api${path}`, {
    method,
    credentials: 'include',
    headers: { 'Content-Type': 'application/json', ...CSRF_HEADER },
    body: body ? JSON.stringify(body) : undefined,
  })
}

/**
 * @param {{ method?: string, body?: unknown, quiet401?: boolean }} options
 *   quiet401: a 401 just throws (used for the startup "who am I" check) instead of logging out.
 */
export async function api(path, { method = 'GET', body, quiet401 = false } = {}) {
  let res = await send(path, method, body)
  if (res.status === 401 && !NO_REFRESH.includes(path)) {
    if (await refreshSession()) res = await send(path, method, body)
    if (res.status === 401 && !quiet401) onSessionExpired()
  }
  const text = await res.text()
  const data = text ? JSON.parse(text) : null
  if (!res.ok) {
    const msg = data?.detail || (data?.errors && Object.values(data.errors).flat().join(' ')) || data?.title || 'Something went wrong'
    const err = new Error(msg)
    err.status = res.status
    throw err
  }
  return data
}

export const CATEGORY_LABEL = { Bathing: 'Bathing', Nursing: 'Nursing', HelpingHand: 'Helping Hand' }
export const CATEGORY_ICON = { Bathing: '🛁', Nursing: '🩺', HelpingHand: '🤝' }

export function formatDate(iso) {
  const d = new Date(iso.endsWith('Z') ? iso : iso + 'Z')
  return d.toLocaleString(undefined, { weekday: 'short', day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' })
}
// CR-018: every amount from the API comes as { amount, currency }. INR is shown as ₹ (Indian digit grouping), AED as "AED".
const FORMATTERS = {
  INR: new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }),
  AED: new Intl.NumberFormat('en-AE', { style: 'currency', currency: 'AED', currencyDisplay: 'code', maximumFractionDigits: 0 }),
}
export const money = m => (m ? (FORMATTERS[m.currency]?.format(m.amount) ?? `${m.currency} ${m.amount}`) : '')
/** CR-019: what a booking costs the elder / family — plan visits are "Included in plan" (no charge). */
export const priceText = b => (b.coveredByPlan ? 'Included in plan (no charge)' : money(b.price))
const TIME_ZONES = { India: 'Asia/Kolkata', UAE: 'Asia/Dubai' }
/** CR-019 review: the last paid day of a plan; the server's period end is exclusive (midnight in the parent's country). */
export const paidUntil = (endIso, country) => {
  const end = new Date(endIso.endsWith('Z') ? endIso : endIso + 'Z')
  return new Date(end.getTime() - 1).toLocaleDateString(undefined, { day: 'numeric', month: 'long', year: 'numeric', timeZone: TIME_ZONES[country] })
}
/** The service price in the given currency (services carry one price per market). */
export const priceIn = (service, currency) => service.prices.find(p => p.currency === currency)
/** Adds up amounts per currency, e.g. caregiver earnings: [{ amount, currency }, ...]. Never mixes currencies. */
export function totalsByCurrency(items) {
  const totals = {}
  for (const m of items) totals[m.currency] = (totals[m.currency] ?? 0) + m.amount
  return Object.entries(totals).map(([currency, amount]) => ({ currency, amount }))
}

export const COUNTRIES = { India: { label: '🇮🇳 India', currency: 'INR' }, UAE: { label: '🇦🇪 UAE', currency: 'AED' } }
