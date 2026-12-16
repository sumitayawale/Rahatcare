import { useRef, useState } from 'react'
import { api, CALLBACK_REASONS, firstName, whatsAppLink } from '../api'
import { useAuth } from '../auth'
import { Dialog } from './Dialog'
import Icon from './Icon'
import Alert from './Alert'

const REASON_ICON = { BookVisit: 'calendar', Question: 'chat', Other: 'phone' }

/**
 * CR-028 / CR-034: "Please call me" in an accessible dialog (the team phones the logged-in user back), and the
 * WhatsApp link when a number is configured for the country. A family member can ask about one parent.
 * useCallMe(elder) gives the trigger + dialog for tiles and nav items.
 */
export function useCallMe(elder) {
  const { config } = useAuth()
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('BookVisit')
  const [done, setDone] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const promise = config?.callbackPromise || 'Our team will call you soon.'
  const sending = useRef(false) // synchronous double-submit guard
  const send = async () => {
    if (sending.current) return
    sending.current = true
    setBusy(true); setError('')
    try {
      const r = await api('/callbacks', { method: 'POST', body: { reason, elderId: elder?.id ?? null } })
      setDone(r.alreadyOpen ? `We already have your request. ${promise}` : `Thank you. ${promise}`)
    } catch (e) { setError(e.message) } finally { sending.current = false; setBusy(false) }
  }
  const close = () => { setOpen(false); setDone(''); setError('') }
  const dialog = open && (
    <Dialog title={done ? 'We will call you' : elder ? `Ask us to call you about ${firstName(elder.fullName)}` : 'Ask us to call you'}
      icon={done ? 'checkCircle' : 'phone'} tone={done ? 'ok' : undefined} onClose={close}
      actions={done
        ? [<button key="ok" className="btn btn-xl" data-autofocus onClick={close}>OK</button>]
        : [<button key="no" className="btn btn-xl btn-ghost" onClick={close}>No, go back</button>,
           <button key="yes" className="btn btn-xl" onClick={send} disabled={busy}>{busy ? 'Sending…' : 'Yes, please call me'}</button>]}>
      {done ? <p>{done}</p> : <>
        <p>What would you like to talk about?</p>
        <div className="choice-grid" role="radiogroup" aria-label="Reason for the call">
          {Object.entries(CALLBACK_REASONS).map(([value, text]) => (
            <button key={value} type="button" role="radio" aria-checked={reason === value} className="choice-card" onClick={() => setReason(value)}
              data-autofocus={reason === value ? true : undefined}>
              <Icon name={REASON_ICON[value]} size={32} /><b>{text}</b>
            </button>
          ))}
        </div>
        <Alert>{error}</Alert>
      </>}
    </Dialog>
  )
  return { open: () => setOpen(true), dialog }
}

export default function SupportBox({ country, elder, showWhatsApp = true }) {
  const { config } = useAuth()
  const callMe = useCallMe(elder)
  const whatsApp = showWhatsApp ? config?.whatsApp?.[country] : null
  return (
    <div className="row">
      <button className="btn btn-lg btn-ghost" onClick={callMe.open}><Icon name="phone" />
        {elder ? `Please call me about ${firstName(elder.fullName)}` : 'Please call me'}</button>
      {whatsApp && <a className="btn btn-lg btn-whatsapp" href={whatsAppLink(whatsApp)} target="_blank" rel="noopener noreferrer">
        <Icon name="chat" />Chat on WhatsApp</a>}
      {callMe.dialog}
    </div>
  )
}
