import { useState } from 'react'
import { api } from '../api'
import Alert from './Alert'

/**
 * One-tap SOS with a confirmation. By default the logged-in elder raises it for themselves.
 * CR-019: a family member raises it for a parent they manage (elder = { id, fullName }).
 */
export default function SosButton({ elder }) {
  const [state, setState] = useState({ sent: false, error: '' })
  const send = async () => {
    const question = elder
      ? `Send an emergency SOS alert for ${elder.fullName} to the RahatCare team now?`
      : 'Send an emergency SOS alert to the RahatCare team now?'
    if (!window.confirm(question)) return
    try {
      if (elder) await api(`/family/elders/${elder.id}/sos`, { method: 'POST', body: {} })
      else await api('/sos', { method: 'POST', body: { message: 'Elder pressed SOS button' } })
      setState({ sent: true, error: '' })
    } catch (e) { setState({ sent: false, error: e.message }) }
  }
  return (
    <div className="sos-box">
      <button className="btn btn-sos" onClick={send}>
        {elder ? `🚨 SOS for ${elder.fullName.split(' ')[0]}` : '🚨 SOS — I need help now'}
      </button>
      {state.sent && <Alert type="success">{elder
        ? `Our team has been alerted and will go to ${elder.fullName.split(' ')[0]} and call you shortly.`
        : 'Help is on the way. Our team has been alerted and will call you shortly.'}</Alert>}
      <Alert>{state.error}</Alert>
    </div>
  )
}
