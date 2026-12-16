import { useEffect, useRef, useState } from 'react'
import { api, dayLabel, firstName } from '../api'
import Alert from './Alert'
import Icon from './Icon'
import { useConfirm } from './Dialog'

const BY = { Elder: 'themselves', Family: 'you', Caregiver: 'the caregiver', Admin: 'our team' }

/** CR-027: a parent's check-in today, on the "My parents" card; "<Name> is OK" after the family member has called them. */
export default function FamilyCheckIn({ elder, onChange }) {
  const [s, setS] = useState(null)
  const [error, setError] = useState('')
  const ask = useConfirm()
  useEffect(() => { api(`/family/elders/${elder.id}/checkin`).then(setS).catch(e => setError(e.message)) }, [elder.id])
  const sending = useRef(false) // one confirmation and one request at a time
  const confirm = async () => {
    if (sending.current) return
    sending.current = true
    try { await confirmOk() } finally { sending.current = false }
  }
  const confirmOk = async () => {
    if (!await ask({ tone: 'ok', icon: 'checkCircle', title: `Is ${elder.fullName} OK today?`,
      message: `Only confirm this if you have spoken to ${firstName(elder.fullName)} today.`, yes: `Yes, ${firstName(elder.fullName)} is OK`, no: 'No, go back' })) return
    try { setS(await api(`/family/elders/${elder.id}/checkin`, { method: 'POST' })); onChange?.() } catch (e) { setError(e.message) }
  }
  if (!s) return <Alert>{error}</Alert>
  if (!s.enabled) return <p className="muted">Daily “I'm OK” is turned off.</p>
  const name = firstName(elder.fullName)
  return (
    <div className="checkin">
      {s.doneToday && <p className="checkin-done"><Icon name="checkCircle" />{name} said “I'm OK” today{s.confirmedByRole && s.confirmedByRole !== 'Elder' ? ` (confirmed by ${BY[s.confirmedByRole] ?? s.confirmedByName})` : ''}</p>}
      {!s.doneToday && s.missed && <p className="alert-missed" role="alert"><Icon name="alert" size={22} /> {name} has not said “I'm OK” today (due by {s.deadline} {s.zone}). Please call {name}. Our team can see this too.</p>}
      {/* Batch A review: the team handled today's miss */}
      {!s.doneToday && !s.missed && s.teamActionToday === 'CalledAllFine' && <p className="checkin-done"><Icon name="checkCircle" />Our team called — all fine</p>}
      {!s.doneToday && !s.missed && s.teamActionToday === 'EscalatedToSos' && <p className="alert-missed">Our team raised an SOS alert for {name} today and is following up.</p>}
      {!s.doneToday && !s.missed && !s.teamActionToday && <p>Daily “I'm OK”: not yet today (due by {s.deadline} {s.zone}).</p>}
      {/* Older misses stay until our team has handled them */}
      {s.openMissedDays.filter(d => d !== s.localDate).map(d => (
        <p key={d} className="alert-missed"><Icon name="alert" size={22} /> {name} did not say “I'm OK” {dayLabel(d, s.country)} (due {s.deadline} {s.zone}). Our team can see this too.</p>
      ))}
      {!s.doneToday && s.teamActionToday !== 'CalledAllFine' && <button className="btn btn-lg btn-ok" style={{ fontSize: 'var(--fs-lg)', minHeight: 'var(--tap-lg)' }} onClick={confirm}><Icon name="check" />{name} is OK</button>}
      <Alert>{error}</Alert>
    </div>
  )
}
