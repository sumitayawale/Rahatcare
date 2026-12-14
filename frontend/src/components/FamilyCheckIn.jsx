import { useEffect, useState } from 'react'
import { api, firstName } from '../api'
import Alert from './Alert'

const BY = { Elder: 'themselves', Family: 'you', Caregiver: 'the caregiver', Admin: 'our team' }

/** CR-027: a parent's check-in today, on the "My parents" card; "<Name> is OK" after the family member has called them. */
export default function FamilyCheckIn({ elder }) {
  const [s, setS] = useState(null)
  const [error, setError] = useState('')
  useEffect(() => { api(`/family/elders/${elder.id}/checkin`).then(setS).catch(e => setError(e.message)) }, [elder.id])
  const confirm = async () => {
    if (!window.confirm(`Have you spoken to ${elder.fullName} today, and are they OK?`)) return
    try { setS(await api(`/family/elders/${elder.id}/checkin`, { method: 'POST' })) } catch (e) { setError(e.message) }
  }
  if (!s) return <Alert>{error}</Alert>
  if (!s.enabled) return <p className="muted">Daily check-in is off.</p>
  const name = firstName(elder.fullName)
  return (
    <div className="checkin">
      {s.doneToday && <p className="checkin-done">✅ {name} checked in today{s.confirmedByRole && s.confirmedByRole !== 'Elder' ? ` (confirmed by ${BY[s.confirmedByRole] ?? s.confirmedByName})` : ''}</p>}
      {!s.doneToday && s.missed && <p className="alert-missed" role="alert">⚠️ {name} has missed today's check-in (due by {s.deadline} {s.zone}). Please call {name}; our team has been alerted too.</p>}
      {!s.doneToday && !s.missed && <p>Daily check-in: not yet today (due by {s.deadline} {s.zone}).</p>}
      {!s.doneToday && <button className="btn btn-lg btn-ok" style={{ fontSize: '1.1rem', minHeight: 56 }} onClick={confirm}>✓ {name} is OK</button>}
      <Alert>{error}</Alert>
    </div>
  )
}
