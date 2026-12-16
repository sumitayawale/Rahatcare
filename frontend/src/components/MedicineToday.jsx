import { useCallback, useEffect, useRef, useState } from 'react'
import { api, firstName, timeOnly, timeWithZone, WITH_FOOD } from '../api'
import Alert from './Alert'
import Icon from './Icon'
import { Skeleton } from './ui'

const STATUS = { Upcoming: 'Later today', Due: 'Due now', Taken: 'Taken', Missed: 'Missed' }
const BY = { Elder: 'self', Family: 'family', Caregiver: 'caregiver' }

/**
 * CR-030: today's doses (in the elder's local time) with a big button for the one that is due.
 * base: '/medicines' (elder), '/family/elders/{id}/medicines' (family), '/bookings/{id}/medicines' (caregiver on a visit).
 * mode decides the button wording: "I took it" / "Mum took it" / "Given".
 */
export default function MedicineToday({ base, mode = 'elder', compact = false, onChange }) {
  const [t, setT] = useState(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const load = useCallback(() => api(`${base}/today`).then(setT).catch(e => setError(e.message)), [base])
  useEffect(() => { load() }, [load])

  const sending = useRef(false) // synchronous double-submit guard
  const mark = async d => {
    if (sending.current) return
    sending.current = true
    setBusy(true); setError('')
    try { setT(await api(`${base}/${d.medicineId}/taken`, { method: 'POST', body: { time: d.time, date: d.localDate || null } })); onChange?.() }
    catch (e) { setError(e.message) } finally { sending.current = false; setBusy(false) }
  }

  if (!t) return error ? <Alert>{error}</Alert> : <Skeleton height={compact ? 60 : 120} />
  if (t.doses.length === 0 && !(t.missedYesterday?.length)) return compact ? null : <p className="muted">No medicines are scheduled for today.</p>
  const label = d => (mode === 'caregiver' ? `✓ Given: ${d.name}` : mode === 'family' ? `✓ ${firstName(t.elderName)} took ${d.name}` : `✓ I took ${d.name}`)
  const due = t.doses.filter(d => d.status === 'Due' || (mode !== 'elder' && d.status === 'Missed'))
  const missed = t.doses.filter(d => d.status === 'Missed')
  const next = t.next

  return (
    <div className="medicines">
      {due.map(d => (
        <div key={`${d.medicineId}-${d.time}`} className={`dose-due ${d.status === 'Missed' ? 'dose-missed' : ''}`} role="status">
          <p><Icon name={d.status === 'Missed' ? 'alert' : 'pill'} size={24} /> <b>{d.status === 'Missed' ? 'Missed' : 'Due now'}: {d.name}</b> {d.dose && `· ${d.dose}`} · {timeWithZone(d.time, t.country)}
            {d.withFood !== 'Any' && ` · ${WITH_FOOD[d.withFood]}`}</p>
          <button className="btn btn-lg btn-ok" onClick={() => mark(d)} disabled={busy}><Icon name="check" />{label(d).replace('✓ ', '')}</button>
        </div>
      ))}
      {mode === 'elder' && missed.length > 0 && <p className="alert-missed">You may have missed: {missed.map(d => `${d.name} (${d.time})`).join(', ')}. Tap below if you took it.</p>}
      {mode === 'elder' && missed.map(d => <button key={`m-${d.medicineId}-${d.time}`} className="btn btn-ghost" onClick={() => mark(d)} disabled={busy}>I took {d.name} ({d.time})</button>)}
      {/* Batch B review: yesterday's misses (e.g. a late-evening dose) are not lost at midnight */}
      {mode !== 'caregiver' && (t.missedYesterday ?? []).map(d => (
        <div key={`y-${d.medicineId}-${d.time}`} className="dose-due dose-missed">
          <p><Icon name="alert" size={24} /> <b>Missed yesterday: {d.name}</b> {d.dose && `· ${d.dose}`} · {timeWithZone(d.time, t.country)}</p>
          <button className="btn btn-ghost" onClick={() => mark(d)} disabled={busy}>
            {mode === 'family' ? `${firstName(t.elderName)} took it yesterday` : 'I took it yesterday'}</button>
        </div>
      ))}
      {next && next.status === 'Upcoming' && <p className="note"><Icon name="clock" size={22} /> Next medicine: <b>{next.name}</b>{next.dose && ` ${next.dose}`} at <b>{timeWithZone(next.time, t.country)}</b></p>}
      {!compact && (
        <ul className="dose-list">
          {t.doses.map(d => (
            <li key={`${d.medicineId}-${d.time}`}>
              <span>{d.time} · {d.name}{d.dose && ` (${d.dose})`}</span>
              <span className={`dose-status dose-${d.status}`}>{STATUS[d.status]}
                {d.status === 'Taken' && d.takenAt && ` ${timeOnly(d.takenAt, t.country)}${d.markedByRole && d.markedByRole !== 'Elder' && mode !== 'elder' ? ` (${BY[d.markedByRole]})` : ''}`}</span>
            </li>
          ))}
        </ul>
      )}
      <Alert>{error}</Alert>
    </div>
  )
}
