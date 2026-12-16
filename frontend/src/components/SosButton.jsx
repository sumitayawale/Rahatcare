import { useRef, useState } from 'react'
import { api, firstName } from '../api'
import { useAuth } from '../auth'
import { Dialog, useConfirm } from './Dialog'
import Icon from './Icon'
import Alert from './Alert'

/**
 * CR-034: SOS with a calm, accessible confirmation (no browser pop-up). By default the logged-in elder raises it for
 * themselves; a family member raises it for a parent they manage (elder = { id, fullName }).
 * useSos(elder) gives the trigger and the result dialog, so tiles and nav items can share it.
 */
/**
 * Emergency numbers by the elder's country (checked 16 Dec 2026, recorded in docs/CHANGE_LOG.md).
 * India: 112 national emergency; ambulance 108 (most states) or 102. UAE: ambulance 998, police 999, fire 997
 * (112 is not an emergency line in the UAE, so it is never shown there).
 */
export const EMERGENCY = {
  India: { number: '112', call: 'Call 112 — police, fire, ambulance', more: 'Ambulance: 108 (most states) or 102' },
  UAE: { number: '998', call: 'Call 998 — ambulance', more: 'Police: 999 · Fire: 997' },
}

/** "If someone's life is in danger…" with a big tap-to-call button for the country's emergency number. */
export function EmergencyNumbers({ country }) {
  const e = EMERGENCY[country]
  if (!e) return <p className="small">If someone's life is in danger, call your local emergency number now.</p>
  return (
    <div className="emergency">
      <p><b>If someone's life is in danger, call {e.number} now.</b></p>
      <a className="btn btn-lg btn-danger-ghost btn-block" href={`tel:${e.number}`}><Icon name="phone" />{e.call}</a>
      <p className="small">{e.more}</p>
    </div>
  )
}

export function useSos(elder) {
  const confirm = useConfirm()
  const { user } = useAuth()
  const [result, setResult] = useState(null) // { ok, message }
  const name = elder ? firstName(elder.fullName) : null
  const country = elder?.country ?? user?.country
  const sending = useRef(false) // one dialog and one alert at a time, even on a double tap
  const send = async () => {
    if (sending.current) return
    sending.current = true
    try { await ask() } finally { sending.current = false }
  }
  const ask = async () => {
    const yes = await confirm({
      tone: 'danger', icon: 'sos',
      title: elder ? `Get help for ${name}?` : 'Do you need help now?',
      message: <>
        <p>{elder ? `We will alert our care team straight away. They will check on ${name} and call you.` : 'We will alert our care team straight away. They will call you back.'}</p>
        <EmergencyNumbers country={country} />
      </>,
      yes: 'Yes, alert our care team', no: 'No, go back',
    })
    if (!yes) return
    try {
      if (elder) await api(`/family/elders/${elder.id}/sos`, { method: 'POST', body: {} })
      else await api('/sos', { method: 'POST', body: { message: 'Elder pressed SOS button' } })
      setResult({ ok: true })
    } catch (e) { setResult({ ok: false, message: e.message }) }
  }
  const dialog = result && (
    <Dialog title={result.ok ? 'Help is on the way' : "We couldn't send the alert"} icon={result.ok ? 'checkCircle' : 'alert'} tone={result.ok ? 'ok' : 'sos'}
      onClose={() => setResult(null)}
      actions={[<button key="ok" className="btn btn-xl" data-autofocus onClick={() => setResult(null)}>OK</button>]}>
      {result.ok
        ? <p>{elder ? `Our team knows. They will check on ${name} and call you soon.` : 'Our team knows. They will call you soon. Stay where you are if you can.'}</p>
        : <><Alert>{result.message}</Alert><p>Please try again, or phone your family.</p><EmergencyNumbers country={country} /></>}
    </Dialog>
  )
  return { send, dialog }
}

export default function SosButton({ elder, className = 'btn btn-lg btn-sos' }) {
  const { send, dialog } = useSos(elder)
  return (
    <>
      <button className={className} onClick={send}>
        <Icon name="sos" />{elder ? `Get help for ${firstName(elder.fullName)}` : 'Help me now'}
      </button>
      {dialog}
    </>
  )
}
