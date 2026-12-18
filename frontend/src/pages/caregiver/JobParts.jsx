import { useState } from 'react'
import { api, currentPosition, firstName, formatDate, money, resizePhoto, timeOnly } from '../../api'
import Alert from '../../components/Alert'
import Icon, { CategoryTile } from '../../components/Icon'
import MedicalIdView from '../../components/MedicalIdView'
import MedicineToday from '../../components/MedicineToday'
import StatusBadge from '../../components/StatusBadge'
import VisitTimeline from '../../components/VisitTimeline'
import { useConfirm } from '../../components/Dialog'
import { Avatar, Chip, StarsRead, useSingleFlight } from '../../components/ui'

export const START_WINDOW_MINUTES = 30 // CR-005: must match BookingService.StartWindowMinutes
export const toDate = iso => new Date(iso.endsWith('Z') ? iso : iso + 'Z')
/** The caregiver's share of a visit (the server's rule: price × share %, rounded to 2 decimals). */
export const shareOf = (price, percent) => ({ amount: Math.round(price.amount * percent) / 100, currency: price.currency })

/** Price, and what the caregiver earns from it. */
export function Pay({ price, percent }) {
  return (
    <p className="job-pay"><Icon name="money" size={22} /><span><b>{money(price)}</b>
      {percent != null && <span className="muted"> · Your earnings ({percent}%): <b className="earn">{money(shareOf(price, percent))}</b></span>}</span></p>
  )
}

/** CR-030: today's doses on a visit (only today's visit can mark them; the server checks). Loaded when opened. */
function JobMedicines({ bookingId }) {
  const [open, setOpen] = useState(false)
  return (
    <details className="card fold" onToggle={e => setOpen(e.currentTarget.open)}>
      <summary><Icon name="pill" size={24} />Today's medicines</summary>
      {open && <div className="fold-body"><MedicineToday base={`/bookings/${bookingId}/medicines`} mode="caregiver" /></div>}
    </details>
  )
}

/** CR-029: the elder's Medical ID on an active job — loaded only when the caregiver opens it. */
function JobMedicalId({ bookingId }) {
  const [medical, setMedical] = useState(null)
  const [error, setError] = useState('')
  const [closed, setClosed] = useState('') // CR-050: not the visit day — a plain note, not an error
  const load = e => {
    if (!e.currentTarget.open || medical) return
    setClosed(''); setError('')
    api(`/bookings/${bookingId}/medical-id`).then(setMedical)
      .catch(err => err.status === 403 ? setClosed(err.message) : setError(err.message))
  }
  return (
    <details className="card fold" onToggle={load}>
      <summary><Icon name="heart" size={24} />Medical ID</summary>
      <div className="fold-body">
        {medical ? <MedicalIdView medical={medical} />
          : closed ? <p className="note" role="status">{closed}. This keeps the elder's health details private.</p>
          : !error && <p className="muted" role="status">Loading…</p>}
        <Alert>{error}</Alert>
      </div>
    </details>
  )
}

/** CR-027: the caregiver confirms the elder is OK today, during the visit (shown only while InProgress). */
function VisitCheckIn({ b }) {
  const [done, setDone] = useState('')
  const [error, setError] = useState('')
  const once = useSingleFlight()
  const confirm = () => once(async () => {
    setError('')
    try { await api(`/bookings/${b.id}/checkin`, { method: 'POST' }); setDone(`Thank you — ${b.elderName}'s “I'm OK” for today is recorded.`) }
    catch (e) { setError(e.message) }
  })
  return (
    <>
      {!done && <button className="btn btn-lg btn-ghost btn-block" onClick={confirm}><Icon name="checkCircle" />I saw {firstName(b.elderName)} — OK today</button>}
      {done && <Alert type="success">{done}</Alert>}
      <Alert>{error}</Alert>
    </>
  )
}

/**
 * CR-031: "I've arrived" — a selfie (front camera on phones), shrunk in the browser to 800 px JPEG, plus the location
 * if the caregiver allows it. Shown from 30 minutes before the visit (the server checks too).
 */
function Arrival({ b, onDone }) {
  const [photo, setPhoto] = useState(null) // { blob, url }
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const once = useSingleFlight()
  const choose = async e => {
    const file = e.target.files?.[0]
    if (!file) return
    setError('')
    try { const blob = await resizePhoto(file); setPhoto({ blob, url: URL.createObjectURL(blob) }) }
    catch { setError('Could not read that photo. Please try again.') }
  }
  const send = () => once(async () => {
    setBusy(true); setError('')
    try {
      const form = new FormData()
      form.append('photo', photo.blob, 'selfie.jpg')
      const pos = await currentPosition()
      if (pos) { form.append('latitude', pos.latitude); form.append('longitude', pos.longitude); form.append('accuracy', pos.accuracy) }
      await api(`/bookings/${b.id}/arrive`, { method: 'POST', body: form })
      onDone()
    } catch (err) { setError(err.message) } finally { setBusy(false) }
  })
  return (
    <div className="stack" style={{ gap: 'var(--sp-3)' }}>
      {!photo && <label className="btn btn-xl btn-block">
        <Icon name="camera" />I've arrived — take a selfie
        <input type="file" accept="image/*" capture="user" onChange={choose} className="sr-only" />
      </label>}
      {photo && <>
        <img src={photo.url} alt="Your selfie" className="arrival-photo" />
        <button className="btn btn-xl btn-block" onClick={send} disabled={busy}><Icon name="check" />{busy ? 'Sending…' : "Send — I've arrived"}</button>
        <button className="btn btn-lg btn-ghost btn-block" onClick={() => setPhoto(null)}><Icon name="camera" />Take again</button>
        <p className="muted small" style={{ margin: 0 }}>Your browser may ask to share your location. That's optional, and only our team sees it.</p>
      </>}
      <Alert>{error}</Alert>
    </div>
  )
}

/**
 * CR-035: one clear "next step" per state (CR-005 start window, CR-031 arrival), with "Can't make it" as a quiet
 * secondary action behind a confirmation. The server re-checks every rule.
 */
function NextStep({ b, now, act }) {
  const ask = useConfirm()
  const once = useSingleFlight() // a second tap while the dialog is open is ignored (it never replaces the first dialog)
  const opensAt = new Date(toDate(b.scheduledAt).getTime() - START_WINDOW_MINUTES * 60000)
  const tooEarly = now < opensAt.getTime()
  const name = firstName(b.elderName)
  const release = () => once('release', async () => {
    if (await ask({ tone: 'danger', icon: 'calendar', title: "Can't make this visit?",
      message: `${b.service.name} for ${name} on ${formatDate(b.scheduledAt, b.country)} goes back to the open list for another caregiver.`,
      yes: 'Yes, give it back', no: 'No, keep it' })) await act(b.id, 'release')
  })
  const complete = () => once('complete', async () => {
    if (await ask({ tone: 'ok', icon: 'checkCircle', title: 'Mark this visit completed?', message: `Only when you have finished the visit with ${name}.`,
      yes: 'Yes, completed', no: 'No, go back' })) await act(b.id, 'complete')
  })
  return (
    <div className="next-step">
      {b.status === 'Accepted' && !b.arrivedAt && tooEarly && <>
        <button className="btn btn-xl btn-block" disabled aria-describedby={`opens-${b.id}`}><Icon name="camera" />I've arrived</button>
        <p className="muted" id={`opens-${b.id}`} style={{ margin: 0 }}><Icon name="lock" size={20} /> Opens at {timeOnly(opensAt.toISOString(), b.country)} — 30 minutes before the visit.</p>
      </>}
      {b.status === 'Accepted' && !b.arrivedAt && !tooEarly && <>
        <Arrival b={b} onDone={() => act(b.id, null)} />
        <button className="btn btn-quiet" onClick={() => act(b.id, 'start')}>Start without a selfie</button>
      </>}
      {b.status === 'Accepted' && b.arrivedAt && <>
        <p className="arrived" style={{ margin: 0 }}><Icon name="checkCircle" size={24} /> You arrived at {timeOnly(b.arrivedAt, b.country)}</p>
        <button className="btn btn-xl btn-block" onClick={() => act(b.id, 'start')}><Icon name="hands" />Start visit</button>
      </>}
      {b.status === 'InProgress' && <>
        {b.arrivedAt && <p className="arrived" style={{ margin: 0 }}><Icon name="checkCircle" size={24} /> Arrived at {timeOnly(b.arrivedAt, b.country)}</p>}
        <button className="btn btn-xl btn-ok btn-block" onClick={complete}><Icon name="check" />Mark completed</button>
      </>}
      {b.status === 'Accepted' && <button className="btn btn-quiet btn-danger-text" onClick={release}>Can't make it</button>}
    </div>
  )
}

/** Chips shown on a job: women-only and "⭐ <name> asked for you" (CR-032). */
export function JobChips({ womenOnly, askedBy }) {
  if (!womenOnly && !askedBy) return null
  return (
    <div className="chips">
      {womenOnly && <Chip tone="primary" icon="user">Women caregivers only</Chip>}
      {askedBy && <Chip tone="accent" icon="starFilled">{askedBy} asked for you</Chip>}
    </div>
  )
}

/** When, with "Today" / "Tomorrow" for nearby days, always in the visit's zone (CR-024). */
export function When({ iso, country }) {
  return <p className="visit-when"><Icon name="clock" size={22} /> {formatDate(iso, country)}</p>
}

/**
 * An assigned job (accepted, in progress or completed). Full contact details come only from the server, and only on
 * jobs assigned to this caregiver (CR-002). `hero` makes it the big "next visit" card.
 */
export function JobCard({ b, percent, now, act, hero }) {
  const active = ['Accepted', 'InProgress'].includes(b.status)
  return (
    <article className={`card job ${hero ? 'job-hero' : ''}`} aria-labelledby={`job-${b.id}`}>
      <div className="visit-head">
        <CategoryTile category={b.service.category} />
        <div className="grow">
          {hero && <span className="kicker kicker-sm">{b.status === 'InProgress' ? 'Now' : 'Your next visit'}</span>}
          <h3 id={`job-${b.id}`}>{b.service.name}</h3>
          <When iso={b.scheduledAt} country={b.country} />
        </div>
        <StatusBadge status={b.status} />
      </div>
      <Pay price={b.price} percent={percent} />
      <JobChips womenOnly={b.womenOnly} />
      {active && <VisitTimeline b={b} />}
      {active && (
        <div className="person">
          <Avatar name={b.elderName} />
          <div className="who"><b>{b.elderName}</b><span className="muted">{b.service.durationMinutes} min visit</span></div>
          {b.elderPhone && <a className="btn btn-lg" href={`tel:${b.elderPhone}`}><Icon name="phone" />Call<span className="sr-only"> {b.elderName}</span></a>}
        </div>
      )}
      {active && b.address && <p className="job-line"><Icon name="location" size={22} /><span>{b.address}</span></p>}
      {active && b.notes && <p className="note job-line"><Icon name="document" size={22} /><span>{b.notes}</span></p>}
      {active && <NextStep b={b} now={now} act={act} />}
      {b.status === 'InProgress' && <VisitCheckIn b={b} />}
      {active && <JobMedicalId bookingId={b.id} />}
      {active && <JobMedicines bookingId={b.id} />}
      {b.status === 'Completed' && (b.rating
        ? <p className="job-line"><StarsRead rating={b.rating} /><span>{b.review ? `“${b.review}”` : 'Rated by the family'}</span></p>
        : <p className="muted" style={{ margin: 0 }}>Not rated yet.</p>)}
    </article>
  )
}
