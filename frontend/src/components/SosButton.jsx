import { useState } from 'react'
import { api, firstName } from '../api'
import { Dialog, useConfirm } from './Dialog'
import Icon from './Icon'
import Alert from './Alert'

/**
 * CR-034: SOS with a calm, accessible confirmation (no browser pop-up). By default the logged-in elder raises it for
 * themselves; a family member raises it for a parent they manage (elder = { id, fullName }).
 * useSos(elder) gives the trigger and the result dialog, so tiles and nav items can share it.
 */
export function useSos(elder) {
  const confirm = useConfirm()
  const [result, setResult] = useState(null) // { ok, message }
  const name = elder ? firstName(elder.fullName) : null
  const send = async () => {
    const yes = await confirm({
      tone: 'danger', icon: 'sos',
      title: elder ? `Send help to ${name}?` : 'Send for help now?',
      message: <>
        <p>{elder ? `Our care team will be alerted straight away, will check on ${name} and call you.` : 'Our care team will be alerted straight away and will call you.'}</p>
        <p className="small">In a life-threatening emergency, please also call 112 (India) or 998 (UAE ambulance).</p>
      </>,
      yes: 'Yes, send help', no: 'No, go back',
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
        ? <p>{elder ? `Our team has been alerted and will go to ${name} and call you shortly.` : 'Our team has been alerted and will call you shortly. Stay where you are if you can.'}</p>
        : <><Alert>{result.message}</Alert><p>Please try again, or phone your family or 112 (India) / 998 (UAE).</p></>}
    </Dialog>
  )
  return { send, dialog }
}

export default function SosButton({ elder, className = 'btn btn-lg btn-sos' }) {
  const { send, dialog } = useSos(elder)
  return (
    <>
      <button className={className} onClick={send}>
        <Icon name="sos" />{elder ? `SOS for ${firstName(elder.fullName)}` : 'SOS — I need help now'}
      </button>
      {dialog}
    </>
  )
}
