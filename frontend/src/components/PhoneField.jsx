import { useEffect, useId, useRef, useState } from 'react'
import Icon from './Icon'
import { DIAL, NUMBER_OF, PHONE_EXAMPLE, formatPhone, localPart, normalizePhone, phoneMessage } from '../phone'

/** A stored number as it should appear in the box when editing: the local part after the +91 / +971 chip, else "+44 …". */
export const phoneForEditing = (stored, country) => (stored ? localPart(stored, country) ?? formatPhone(stored) : '')

/**
 * CR-038: a country-aware phone input. Shows the country code (+91 / +971) as a chip, big digits, a plain example,
 * and — as the person types — how the number will be saved ("+91 98765 43210") or what to change. "Another country"
 * lets families abroad type their own number with + and the country code. The server checks again.
 * value = the text in the box (what the person typed); the server reads it by `country`.
 */
export default function PhoneField({ label, value, onChange, country = 'India', kind = 'mobile', required = false, hint, autoComplete }) {
  const id = useId()
  const input = useRef(null)
  const [touched, setTouched] = useState(false)
  const international = /^\s*(\+|00)/.test(value ?? '')
  const e164 = value ? normalizePhone(value, country, kind) : null
  const message = value && !e164 ? phoneMessage(country, kind) : ''
  useEffect(() => { input.current?.setCustomValidity(message) }, [message]) // the form won't submit a number we can't use

  const switchTo = intl => { onChange(intl ? '+' : ''); setTouched(false); requestAnimationFrame(() => input.current?.focus()) }
  return (
    <div className="field phone-field">
      <label htmlFor={id}>{label}{!required && <span className="hint"> (optional)</span>}</label>
      <div className={`phone-input ${international ? 'intl' : ''}`}>
        {!international && <span className="phone-prefix" aria-hidden="true">{DIAL[country]}</span>}
        <input id={id} ref={input} type="tel" inputMode="tel" autoComplete={autoComplete} required={required} maxLength={30}
          value={value ?? ''} onChange={e => onChange(e.target.value)} onBlur={() => setTouched(true)}
          placeholder={international ? '+44 7700 900123' : PHONE_EXAMPLE[country]}
          aria-describedby={`${id}-hint ${id}-status`} aria-invalid={touched && !!message ? true : undefined} />
      </div>
      <span className="hint" id={`${id}-hint`}>{hint ?? (international
        ? 'Start with + and the country code, e.g. +44 7700 900123.'
        : `${NUMBER_OF[country] ?? 'A local number'}, e.g. ${PHONE_EXAMPLE[country]}.`)}</span>
      <span id={`${id}-status`} aria-live="polite" className="phone-status">
        {e164 && <span className="phone-ok"><Icon name="checkCircle" size={22} />Saved as {formatPhone(e164)}</span>}
        {touched && message && <span className="phone-bad"><Icon name="alert" size={22} />{message}</span>}
      </span>
      <button type="button" className="btn btn-quiet btn-sm phone-switch" onClick={() => switchTo(!international)}>
        {international ? `Use ${(NUMBER_OF[country] ?? 'a local number').toLowerCase()}` : 'Number from another country?'}</button>
    </div>
  )
}
