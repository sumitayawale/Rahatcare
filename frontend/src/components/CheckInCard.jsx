import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, firstName } from '../api'
import Alert from './Alert'
import Icon, { IconTile } from './Icon'
import { Skeleton } from './ui'

/** CR-027 / CR-034: the elder's own big "I'm OK today" button (shown on their home page until done). */
export default function CheckInCard() {
  const [status, setStatus] = useState(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  useEffect(() => { api('/checkin').then(setStatus).catch(e => setError(e.message)) }, [])

  const sending = useRef(false) // synchronous double-submit guard
  const confirm = async () => {
    if (sending.current) return
    sending.current = true
    setBusy(true); setError('')
    try { setStatus(await api('/checkin', { method: 'POST' })) } catch (e) { setError(e.message) } finally { sending.current = false; setBusy(false) }
  }

  if (!status) return error ? <Alert>{error}</Alert> : <Skeleton height={180} />
  return (
    <section className="card checkin" aria-labelledby="checkin-title">
      <div className="card-head"><IconTile name="checkCircle" tone="ok" /><h2 id="checkin-title">How are you today?</h2></div>
      {!status.enabled
        ? <p className="muted">Your daily “I'm OK” is turned off. <Link to="/safety">Turn it on in My health</Link>. Then your family and our team know you are fine each day.</p>
        : status.doneToday
          ? <p className="checkin-done" role="status"><Icon name="checkCircle" />Thank you, {firstName(status.elderName)}. See you tomorrow!</p>
          : <>
              {status.missed && <p className="alert-missed">You have not said “I'm OK” today. Please tap the button so we know you are fine.</p>}
              <button className="btn btn-ok" onClick={confirm} disabled={busy}>{busy ? 'Saving…' : "I'm well today"}<Icon name="check" /></button>
              <p className="muted">Please tap before {status.deadline} ({status.zone}). If you don't, our team and your family will see it in the app.</p>
            </>}
      <Alert>{error}</Alert>
    </section>
  )
}
