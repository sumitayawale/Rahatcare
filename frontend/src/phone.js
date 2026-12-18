/**
 * CR-038: the same phone rules as the server (backend Services/PhoneRules.cs), so forms can say at once whether a
 * number works and show how it will be saved. The server always checks again and stores the international (E.164) form.
 */
export const DIAL = { India: '+91', UAE: '+971' }
export const PHONE_EXAMPLE = { India: '98765 43210', UAE: '050 123 4567' }
export const NUMBER_OF = { India: 'An Indian number', UAE: 'A UAE number' }
const MAX = 30

export function phoneMessage(country, kind = 'mobile') {
  if (kind === 'any') return country === 'UAE'
    ? 'Please enter a phone number like 050 123 4567 or 04 123 4567, or with a country code like +44 20 7946 0958'
    : 'Please enter a phone number like 98765 43210 or 020 2553 1234, or with a country code like +44 20 7946 0958'
  return country === 'UAE'
    ? 'Please enter a mobile number like 050 123 4567, or with a country code like +44 7700 900123'
    : 'Please enter a mobile number like 98765 43210, or with a country code like +44 7700 900123'
}

const trunk = s => (s.startsWith('0') ? s.slice(1) : s)
function india(n, kind) {
  if (!/^\d{10}$/.test(n)) return null
  return /^[6-9]/.test(n) || (kind === 'any' && /^[1-5]/.test(n)) ? `+91${n}` : null
}
function uae(n, kind) {
  if (/^5\d{8}$/.test(n) || (kind === 'any' && /^[234679]\d{7}$/.test(n))) return `+971${n}` // landlines: doctor only
  return null
}
// Spaces of any kind, tabs and invisible format characters (e.g. from copy-paste) are ignored, as on the server.
const IGNORED = /[\p{Zs}\p{Cf}\t\-.()]/u

/** What the person typed → "+919876543210", or null when it isn't a number we can use. */
export function normalizePhone(input, country, kind = 'mobile') {
  const raw = (input ?? '').trim()
  if (!raw || raw.length > MAX) return null
  let s = ''
  for (const ch of raw) {
    if (/[0-9]/.test(ch)) s += ch
    else if (ch === '+' && s === '') s += ch
    else if (IGNORED.test(ch)) continue
    else return null
  }
  if (s.startsWith('00')) s = `+${s.slice(2)}`
  if (s.startsWith('+')) {
    const d = s.slice(1)
    if (!d) return null
    if (d.startsWith('91')) return india(trunk(d.slice(2)), kind)
    if (d.startsWith('971')) return uae(trunk(d.slice(3)), kind)
    return d.length >= 8 && d.length <= 15 && d[0] !== '0' ? s : null
  }
  if (country === 'UAE') return s.startsWith('971') && s.length > 9 ? uae(trunk(s.slice(3)), kind) : uae(trunk(s), kind)
  return s.startsWith('91') && s.length === 12 ? india(s.slice(2), kind) : india(trunk(s), kind)
}

export const isE164 = p => /^\+[1-9]\d{7,14}$/.test(p ?? '')

/** "+91 90000 00002", "+971 50 000 0002", "+971 4 123 4567"; others as stored. */
export function formatPhone(p) {
  if (!isE164(p)) return p ?? ''
  const d = p.slice(1)
  if (d.startsWith('91') && d.length === 12) return `+91 ${d.slice(2, 7)} ${d.slice(7)}`
  if (d.startsWith('9715') && d.length === 12) return `+971 ${d.slice(3, 5)} ${d.slice(5, 8)} ${d.slice(8)}`
  if (d.startsWith('971') && d.length === 11) return `+971 ${d[3]} ${d.slice(4, 7)} ${d.slice(7)}`
  return p
}

/** For editing a stored number: the local part when it belongs to the country (shown after the +91 / +971 chip). */
export function localPart(p, country) {
  const dial = DIAL[country]
  if (!isE164(p) || !dial || !p.startsWith(dial)) return null
  const f = formatPhone(p)
  return f.startsWith(dial) ? f.slice(dial.length).trim() : null
}
