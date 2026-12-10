const BASE = import.meta.env.VITE_API_URL ?? ''

// CR-009: the login session lives in httpOnly cookies set by the server; this code never sees or stores a token.
// Every request sends this header; the server refuses cookie-authenticated changes without it (CSRF protection).
const CSRF_HEADER = { 'X-Requested-With': 'SahayCare' }
const NO_REFRESH = ['/auth/login', '/auth/register', '/auth/refresh', '/auth/logout']

let onSessionExpired = () => {}
/** Called by AuthProvider: what to do when the session cannot be renewed (log out, go to /login). */
export function setSessionExpiredHandler(fn) { onSessionExpired = fn }

let refreshing = null
/** One refresh at a time, shared by all requests that got a 401 together. */
function refreshSession() {
  refreshing ??= fetch(`${BASE}/api/auth/refresh`, { method: 'POST', credentials: 'include', headers: CSRF_HEADER })
    .then(r => r.ok)
    .catch(() => false)
    .finally(() => { refreshing = null })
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
export const rupees = n => `₹${Number(n).toLocaleString('en-IN')}`
