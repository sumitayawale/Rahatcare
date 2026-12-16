import { useCallback, useEffect, useState } from 'react'
import { api, CATEGORY_ICON, currentPosition, formatDate, money, resizePhoto, timeOnly } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'
import MedicalIdView from '../components/MedicalIdView'
import MedicineToday from '../components/MedicineToday'

/** CR-030: today's doses on a visit (only today's visit can mark them; the server checks). Loaded when opened. */
function JobMedicines({ bookingId }) {
  const [open, setOpen] = useState(false)
  return (
    <details className="medical" onToggle={e => setOpen(e.currentTarget.open)}>
      <summary>💊 Today's medicines</summary>
      {open && <MedicineToday base={`/bookings/${bookingId}/medicines`} mode="caregiver" />}
    </details>
  )
}

/**
 * CR-031: "I've arrived" — a selfie (front camera on phones), shrunk in the browser to 800 px JPEG, plus the location
 * if the caregiver allows it. Shown from 30 minutes before the visit (the server checks too).
 */
function Arrival({ b, tooEarly, onDone }) {
  const [photo, setPhoto] = useState(null) // { blob, url }
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  if (b.arrivedAt) return <p className="arrived">✅ You checked in at {timeOnly(b.arrivedAt, b.country)}</p>
  const choose = async e => {
    const file = e.target.files?.[0]
    if (!file) return
    setError('')
    try { const blob = await resizePhoto(file); setPhoto({ blob, url: URL.createObjectURL(blob) }) }
    catch { setError('Could not read that photo. Please try again.') }
  }
  const send = async () => {
    setBusy(true); setError('')
    try {
      const form = new FormData()
      form.append('photo', photo.blob, 'selfie.jpg')
      const pos = await currentPosition()
      if (pos) { form.append('latitude', pos.latitude); form.append('longitude', pos.longitude); form.append('accuracy', pos.accuracy) }
      await api(`/bookings/${b.id}/arrive`, { method: 'POST', body: form })
      onDone()
    } catch (err) { setError(err.message) } finally { setBusy(false) }
  }
  return (
    <div className="arrival" style={{ flexBasis: '100%' }}>
      {!photo && <label className={`btn btn-lg ${tooEarly ? 'btn-disabled' : ''}`} aria-disabled={tooEarly}>
        📍 I've arrived — take a selfie
        <input type="file" accept="image/*" capture="user" onChange={choose} disabled={tooEarly} style={{ display: 'none' }} />
      </label>}
      {photo && <>
        <img src={photo.url} alt="Your selfie" className="arrival-photo" />
        <div className="row">
          <button className="btn btn-lg" onClick={send} disabled={busy}>{busy ? 'Sending…' : "Send — I've arrived"}</button>
          <button className="btn btn-lg btn-ghost" onClick={() => setPhoto(null)}>Take again</button>
        </div>
        <p className="muted">Your browser may ask to share your location; that's optional. Only our team sees it.</p>
      </>}
      <Alert>{error}</Alert>
    </div>
  )
}

/** CR-029: the elder's Medical ID on an active job — loaded only when the caregiver opens it. */
function JobMedicalId({ bookingId }) {
  const [medical, setMedical] = useState(null)
  const [error, setError] = useState('')
  const load = e => {
    if (!e.currentTarget.open || medical) return
    api(`/bookings/${bookingId}/medical-id`).then(setMedical).catch(err => setError(err.message))
  }
  return (
    <details className="medical" onToggle={load}>
      <summary>🩺 Medical ID</summary>
      {medical ? <MedicalIdView medical={medical} /> : !error && <p className="muted">Loading…</p>}
      <Alert>{error}</Alert>
    </details>
  )
}

/** CR-027: the caregiver confirms the elder is OK today, during the visit (shown only while InProgress). */
function VisitCheckIn({ b }) {
  const [done, setDone] = useState('')
  const [error, setError] = useState('')
  const confirm = async () => {
    setError('')
    try { await api(`/bookings/${b.id}/checkin`, { method: 'POST' }); setDone(`Thank you — ${b.elderName}'s check-in for today is recorded.`) }
    catch (e) { setError(e.message) }
  }
  return (
    <>
      {!done && <button className="btn btn-ghost" onClick={confirm}>✓ {b.elderName.split(' ')[0]} is OK today</button>}
      {done && <Alert type="success">{done}</Alert>}
      <Alert>{error}</Alert>
    </>
  )
}

const START_WINDOW_MINUTES = 30 // CR-005: must match BookingService.StartWindowMinutes

const toDate = iso => new Date(iso.endsWith('Z') ? iso : iso + 'Z')

/** Shows only what the server sent: full contact details only on active jobs assigned to this caregiver (CR-002). */
function JobCard({ b, children }) {
  return (
    <div className="card booking">
      <div className="booking-head">
        <h3>{CATEGORY_ICON[b.service.category]} {b.service.name}</h3>
        <StatusBadge status={b.status} />
      </div>
      <p><b>{formatDate(b.scheduledAt, b.country)}</b> · {money(b.price)} · {b.service.durationMinutes} min</p>
      <p>👵 {b.elderName}{b.elderPhone && <> · <a href={`tel:${b.elderPhone}`}>📞 {b.elderPhone}</a></>}</p>
      {b.address && <p className="muted">📍 {b.address}</p>}
      {b.notes && <p className="note">📝 {b.notes}</p>}
      {b.rating && <p>Rated <span aria-hidden="true">{'★'.repeat(b.rating)}</span> {b.rating} out of 5 {b.review && `“${b.review}”`}</p>}
      <div className="row">{children}</div>
    </div>
  )
}

/** Open request: reduced details only (service, time, "Locality, City"). Elder's name, address and phone appear after accepting. */
/** CR-024: open jobs carry no country; caregivers only ever see jobs in their own country (CR-018), so use theirs. */
function OpenJobCard({ j, country, children }) {
  return (
    <div className="card booking">
      <div className="booking-head">
        <h3>{CATEGORY_ICON[j.service.category]} {j.service.name}</h3>
        <StatusBadge status={j.status} />
      </div>
      <p><b>{formatDate(j.scheduledAt, country)}</b> · {money(j.price)} · {j.service.durationMinutes} min</p>
      {j.askedForYouBy && <p className="arrived">⭐ {j.askedForYouBy} asked for you</p>}
      <p>📍 {j.area || 'Area shared after you accept'}</p>
      <p className="muted">The elder's name, full address and phone number are shown after you accept the job.</p>
      <div className="row">{children}</div>
    </div>
  )
}

export default function CaregiverDashboard() {
  const { user } = useAuth()
  const [verified, setVerified] = useState(user.isVerified)
  const [open, setOpen] = useState([])
  const [mine, setMine] = useState([])
  const [earnings, setEarnings] = useState(null) // CR-019 review: the caregiver's share, worked out by the server
  const [error, setError] = useState('')
  const [now, setNow] = useState(() => Date.now())

  const load = useCallback(async () => {
    try {
      const [me, m, e] = await Promise.all([api('/auth/me'), api('/bookings/mine'), api('/bookings/earnings')])
      setVerified(me.isVerified); setMine(m); setEarnings(e)
      // CR-002: open jobs are only for verified caregivers.
      setOpen(me.isVerified ? await api('/bookings/open') : [])
    } catch (e) { setError(e.message) }
  }, [])
  useEffect(() => { load() }, [load])
  useEffect(() => { const t = setInterval(() => setNow(Date.now()), 30000); return () => clearInterval(t) }, [])

  const act = async (id, action) => {
    setError('')
    try { await api(`/bookings/${id}/${action}`, { method: 'POST' }) }
    catch (e) { setError(e.message) } // CR-003: e.g. "Another caregiver has already accepted this job"
    await load() // always refresh so the list matches what really happened
  }

  const active = mine.filter(b => ['Accepted', 'InProgress'].includes(b.status))
  const done = mine.filter(b => b.status === 'Completed')
  // CR-018: earnings per currency, never added across currencies. CR-019 review: the caregiver's share of every
  // completed visit's value, care plan visits included.
  const earned = (earnings?.earned ?? []).filter(m => m.amount > 0)

  return (
    <>
      <div className="page-head">
        <h1>My jobs</h1>
        <button className="btn btn-ghost" onClick={load}>↻ Refresh</button>
      </div>
      {!verified && <Alert type="warning">Your profile is awaiting verification by our team. Jobs near you will appear here once you are verified.</Alert>}
      <Alert>{error}</Alert>
      <div className="stats">
        <div className="stat"><span>{active.length}</span>Upcoming</div>
        <div className="stat"><span>{done.length}</span>Completed</div>
        <div className="stat"><span>{earned.length ? earned.map(money).join(' + ') : money({ amount: 0, currency: user.currency })}</span>
          Your earnings{earnings && ` (${earnings.sharePercent}%)`}</div>
      </div>

      <h2>My schedule</h2>
      {active.length === 0 && <p className="muted">No upcoming jobs.{verified && ' Accept one below.'}</p>}
      <div className="list">
        {active.map(b => {
          // CR-005: the visit can be started from 30 minutes before the scheduled time.
          const opensAt = new Date(toDate(b.scheduledAt).getTime() - START_WINDOW_MINUTES * 60000)
          const tooEarly = now < opensAt.getTime()
          return (
            <JobCard key={b.id} b={b}>
              {b.status === 'Accepted' && <Arrival b={b} tooEarly={tooEarly} onDone={load} />}
              {b.status === 'InProgress' && b.arrivedAt && <p className="arrived" style={{ flexBasis: '100%' }}>✅ Arrived at {timeOnly(b.arrivedAt, b.country)}</p>}
              {b.status === 'Accepted' && <>
                <button className="btn" disabled={tooEarly} aria-describedby={tooEarly ? `start-hint-${b.id}` : undefined}
                  onClick={() => act(b.id, 'start')}>Start visit</button>
                <button className="btn btn-ghost" onClick={() => act(b.id, 'release')}>Can't make it</button>
                {tooEarly && <p className="muted" id={`start-hint-${b.id}`}>You can start this visit from {formatDate(opensAt.toISOString(), b.country)}.</p>}
              </>}
              {b.status === 'InProgress' && <button className="btn" onClick={() => act(b.id, 'complete')}>Mark completed</button>}
              {b.status === 'InProgress' && <VisitCheckIn b={b} />}
              <div style={{ flexBasis: '100%' }}><JobMedicalId bookingId={b.id} /></div>
              <div style={{ flexBasis: '100%' }}><JobMedicines bookingId={b.id} /></div>
            </JobCard>
          )
        })}
      </div>

      <h2>Open requests near you</h2>
      {!verified && <p className="muted">Open jobs will appear here once our team has verified your profile.</p>}
      {verified && open.length === 0 && <p className="muted">No open requests matching your skills right now.</p>}
      <div className="list">
        {open.map(j => (
          <OpenJobCard key={j.id} j={j} country={user.country}>
            <button className="btn" onClick={() => act(j.id, 'accept')}>Accept job</button>
          </OpenJobCard>
        ))}
      </div>

      {done.length > 0 && <>
        <h2>Completed</h2>
        <div className="list">{done.map(b => <JobCard key={b.id} b={b} />)}</div>
      </>}
    </>
  )
}
