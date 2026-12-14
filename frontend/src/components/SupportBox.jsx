import { useState } from 'react'
import { api, CALLBACK_REASONS, firstName, whatsAppLink } from '../api'
import { useAuth } from '../auth'
import Alert from './Alert'

/**
 * CR-028: "Please call me" (the team phones the logged-in user back) and, when a WhatsApp number is configured for the
 * country, a "Chat on WhatsApp" link. A family member can ask about one parent (elder = { id, fullName }).
 */
export default function SupportBox({ country, elder, showWhatsApp = true }) {
  const { config } = useAuth()
  const [reason, setReason] = useState('BookVisit')
  const [open, setOpen] = useState(false)
  const [done, setDone] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const whatsApp = showWhatsApp ? config?.whatsApp?.[country] : null
  const promise = config?.callbackPromise || 'Our team will call you soon.'

  const send = async () => {
    setBusy(true); setError('')
    try {
      const r = await api('/callbacks', { method: 'POST', body: { reason, elderId: elder?.id ?? null } })
      setDone(r.alreadyOpen ? `We already have your request. ${promise}` : `Thank you. ${promise}`)
      setOpen(false)
    } catch (e) { setError(e.message) } finally { setBusy(false) }
  }

  const label = elder ? `📞 Please call me about ${firstName(elder.fullName)}` : '📞 Please call me'
  return (
    <div className="support">
      <div className="row">
        {!open && !done && <button className="btn btn-lg" onClick={() => setOpen(true)}>{label}</button>}
        {whatsApp && <a className="btn btn-lg btn-whatsapp" href={whatsAppLink(whatsApp)} target="_blank" rel="noopener noreferrer">💬 Chat on WhatsApp</a>}
      </div>
      {open && (
        <fieldset className="card">
          <legend>What would you like to talk about?</legend>
          {Object.entries(CALLBACK_REASONS).map(([value, text]) => (
            <label key={value} className="check"><input type="radio" name={`reason-${elder?.id ?? 'me'}`} value={value}
              checked={reason === value} onChange={() => setReason(value)} /> {text}</label>
          ))}
          <div className="row">
            <button className="btn btn-lg" onClick={send} disabled={busy}>{busy ? 'Sending…' : 'Yes, please call me'}</button>
            <button className="btn btn-lg btn-ghost" onClick={() => setOpen(false)}>Go back</button>
          </div>
        </fieldset>
      )}
      {done && <Alert type="success">{done}</Alert>}
      <Alert>{error}</Alert>
    </div>
  )
}
