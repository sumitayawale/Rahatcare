import { useId, useRef } from 'react'
import PhoneField from './PhoneField'
import { useAuth } from '../auth'

// The relationship words people know; "Family" is the managing family member (offered only in the family's forms).
export const RELATIONS = [['Son', 'Son'], ['Daughter', 'Daughter'], ['Spouse', 'Husband or wife'], ['Sibling', 'Brother or sister'],
  ['Friend', 'Friend'], ['Neighbour', 'Neighbour'], ['Other', 'Other']]
export const RELATION_WORD = { ...Object.fromEntries(RELATIONS.map(([v, t]) => [v, t.toLowerCase()])), Family: 'family member' }
export const EMPTY_CONTACT = { name: '', relation: '', phone: '', consent: false }
export const DEFAULT_CONSENT_TEXT =
  "I confirm this person knows I've listed them and agrees that RahatCare or my family may phone or message them about my care (for example if I press SOS or miss a daily check-in)."

/** The request body the API expects (empty fields as nulls). */
export const contactBody = c => ({ name: c.name.trim(), relation: c.relation || null, phone: c.phone.trim(), consent: !!c.consent })

/**
 * CR-038: name, relationship (big choice buttons), phone (PhoneField) and the consent tick with the v1 sentence.
 * Changing the person or their number un-ticks the consent box: they need to agree for the new details (the server
 * applies the same rule).
 */
export default function EmergencyContactFields({ value, onChange, country, required = false, consentRequired = false, legend = 'Emergency contact', children }) {
  const id = useId()
  const { config } = useAuth()
  const consentText = config?.consent?.emergencyContact ?? DEFAULT_CONSENT_TEXT
  const change = patch => onChange({ ...value, ...patch, consent: 'consent' in patch ? patch.consent : false })
  // CR-038 review: a real radio group — one Tab stop (the chosen option, else the first), arrow keys move and choose.
  const group = useRef(null)
  const chosen = RELATIONS.findIndex(([v]) => v === value.relation)
  const onKey = (e, i) => {
    const step = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key]
    const to = e.key === 'Home' ? 0 : e.key === 'End' ? RELATIONS.length - 1 : step ? (i + step + RELATIONS.length) % RELATIONS.length : null
    if (to === null) return
    e.preventDefault()
    change({ relation: RELATIONS[to][0] })
    group.current?.querySelectorAll('[role="radio"]')[to]?.focus()
  }
  return (
    <fieldset className="contact-fields">
      <legend>{legend}{!required && <span className="hint"> (optional)</span>}</legend>
      {children}
      <label className="field" htmlFor={`${id}-name`}>Their name</label>
      <input id={`${id}-name`} required={required} minLength={2} maxLength={100} autoComplete="off" value={value.name}
        onChange={e => change({ name: e.target.value })} placeholder="e.g. Ravi" />
      <div className="field">
        <span id={`${id}-rel`} className="field-label">How are they related to you?</span>
        <div className="relation-grid" role="radiogroup" aria-labelledby={`${id}-rel`} ref={group}>
          {RELATIONS.map(([v, text], i) => (
            <button key={v} type="button" role="radio" aria-checked={value.relation === v} className="pick"
              tabIndex={i === (chosen >= 0 ? chosen : 0) ? 0 : -1} onKeyDown={e => onKey(e, i)}
              onClick={() => change({ relation: v })}>{text}</button>
          ))}
        </div>
      </div>
      <PhoneField label="Their phone" value={value.phone} onChange={phone => change({ phone })} country={country} required={required} />
      <label className="toggle consent">
        <input type="checkbox" required={consentRequired} checked={!!value.consent} onChange={e => onChange({ ...value, consent: e.target.checked })} />
        <span>{consentText}</span>
      </label>
    </fieldset>
  )
}
