const BASE = import.meta.env.VITE_API_URL ?? ''

export function getToken() { return localStorage.getItem('token') }

export async function api(path, { method = 'GET', body } = {}) {
  const headers = { 'Content-Type': 'application/json' }
  const token = getToken()
  if (token) headers.Authorization = `Bearer ${token}`
  const res = await fetch(`${BASE}/api${path}`, { method, headers, body: body ? JSON.stringify(body) : undefined })
  if (res.status === 401 && token) {
    localStorage.removeItem('token')
    localStorage.removeItem('user')
  }
  const text = await res.text()
  const data = text ? JSON.parse(text) : null
  if (!res.ok) {
    const msg = data?.detail || (data?.errors && Object.values(data.errors).flat().join(' ')) || data?.title || 'Something went wrong'
    throw new Error(msg)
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
