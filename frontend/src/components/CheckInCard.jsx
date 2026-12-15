import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, firstName } from '../api'
import Alert from './Alert'

/** CR-027: the elder's own big "I'm OK today" button (shown on their home page until done). */
export default function CheckInCard() {
  const [status, setStatus] = useState(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  useEffect(() => { api('/checkin').then(setStatus).catch(e => setError(e.message)) }, [])

  const confirm = async () => {
    setBusy(true); setError('')
    try { setStatus(await api('/checkin', { method: 'POST' })) } catch (e) { setError(e.message) } finally { setBusy(false) }
  }

  if (!status) return <Alert>{error}</Alert>
  if (!status.enabled) {
    return <p className="muted">Daily “I'm OK” check-in is off. <Link to="/safety">Turn it on in My safety</Link>.</p>
  }
  return (
    <section className="card checkin" aria-labelledby="checkin-title">
      <h2 id="checkin-title" style={{ margin: 0 }}>Daily check-in</h2>
      {status.doneToday
        ? <p className="checkin-done" role="status">Thanks, {firstName(status.elderName)} — see you tomorrow ✓</p>
        : <>
            {status.missed && <p className="alert-missed">You haven't checked in yet today. Please tap the button so we know you're fine.</p>}
            <button className="btn btn-ok" onClick={confirm} disabled={busy}>{busy ? 'Saving…' : "I'm OK today ✓"}</button>
            <p className="muted">Please tap before {status.deadline} ({status.zone}). If you don't, our team and your family will check on you.</p>
          </>}
      <Alert>{error}</Alert>
    </section>
  )
}
