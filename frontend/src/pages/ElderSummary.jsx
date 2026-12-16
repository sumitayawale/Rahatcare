import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api, formatDate, formatMonth, paidUntil, priceText } from '../api'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'
import VisitProgress from '../components/VisitProgress'


/** CR-019: monthly summary for one parent — plan, visits used and this month's visits. */
export default function ElderSummary() {
  const { id } = useParams()
  const [s, setS] = useState(null)
  const [error, setError] = useState('')
  useEffect(() => { api(`/family/elders/${id}/summary`).then(setS).catch(e => setError(e.message)) }, [id])
  if (error) return <Alert>{error}</Alert>
  if (!s) return <p className="muted" role="status">Loading…</p>

  return (
    <>
      <div className="page-head">
        <h1>{s.elder.fullName} — {formatMonth(s.monthStart, s.elder.country)}</h1>
        <Link to="/family" className="btn btn-ghost">← My parents</Link>
      </div>
      <div className="card">
        <h2>Care plan</h2>
        {!s.plan && <p>No care plan. Each visit is paid on its own.</p>}
        {s.plan?.status === 'Pending' && <p>⏳ {s.plan.planName} requested — our team will contact you for payment.</p>}
        {s.plan?.status === 'Active' && <>
          <p><b>{s.plan.planName}</b> is active, paid until <b>{paidUntil(s.plan.currentPeriodEnd, s.elder.country)}</b>.
            Visits after that date are charged normally until the next payment.</p>
          <ul className="allowance">
            {s.allowance.map(a => <li key={a.serviceId}><b>{a.serviceName}</b>: {a.used} of {a.included} visits used</li>)}
          </ul>
        </>}
      </div>
      <h2>Visits this month</h2>
      {s.visits.length === 0 ? <p className="muted">No visits this month yet. <Link to={`/family/elders/${id}/book`}>Book a visit →</Link></p> : (
        <div className="list">
          {s.visits.map(b => (
            <div key={b.id} className="card booking">
              <div className="booking-head">
                <h3>{b.service.name}</h3>
                <StatusBadge status={b.status} />
              </div>
              <p><b>{formatDate(b.scheduledAt, b.country)}</b> · {priceText(b)}</p>
              <p>Caregiver: {b.caregiverName ? <b>{b.caregiverName}</b>
                : b.cancelledCaregiverName ? <><b>{b.cancelledCaregiverName}</b> <span className="muted">(was assigned)</span></>
                : <span className="muted">{b.status === 'Cancelled' ? 'none' : 'not assigned yet'}</span>}</p>
              <VisitProgress b={b} />
              {b.rating && <p>Rating: <span aria-hidden="true">{'★'.repeat(b.rating)}{'☆'.repeat(5 - b.rating)}</span> {b.rating} out of 5</p>}
            </div>
          ))}
        </div>
      )}
      <p className="muted">To cancel or rate a visit, go to <Link to="/bookings">Visits</Link>.</p>
    </>
  )
}
