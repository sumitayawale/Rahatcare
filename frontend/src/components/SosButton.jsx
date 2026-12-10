import { useState } from 'react'
import { api } from '../api'
import Alert from './Alert'

export default function SosButton() {
  const [state, setState] = useState({ sent: false, error: '' })
  const send = async () => {
    if (!window.confirm('Send an emergency SOS alert to the SahayCare team now?')) return
    try {
      await api('/sos', { method: 'POST', body: { message: 'Elder pressed SOS button' } })
      setState({ sent: true, error: '' })
    } catch (e) { setState({ sent: false, error: e.message }) }
  }
  return (
    <div className="sos-box">
      <button className="btn btn-sos" onClick={send}>🚨 SOS — I need help now</button>
      {state.sent && <Alert type="success">Help is on the way. Our team has been alerted and will call you shortly.</Alert>}
      <Alert>{state.error}</Alert>
    </div>
  )
}
