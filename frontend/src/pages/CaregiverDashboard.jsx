import { useCallback, useEffect, useState } from 'react'
import { api, CATEGORY_ICON, formatDate, rupees } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'

function JobCard({ b, children }) {
  return (
    <div className="card booking">
      <div className="booking-head">
        <h3>{CATEGORY_ICON[b.service.category]} {b.service.name}</h3>
        <StatusBadge status={b.status} />
      </div>
      <p><b>{formatDate(b.scheduledAt)}</b> · {rupees(b.service.price)} · {b.service.durationMinutes} min</p>
      <p>👵 {b.elderName}{b.status !== 'Requested' && <> · <a href={`tel:${b.elderPhone}`}>📞 {b.elderPhone}</a></>}</p>
      <p className="muted">📍 {b.address}</p>
      {b.notes && <p className="note">📝 {b.notes}</p>}
      {b.rating && <p>Rated {'★'.repeat(b.rating)} {b.review && `“${b.review}”`}</p>}
      <div className="row">{children}</div>
    </div>
  )
}

export default function CaregiverDashboard() {
  const { user } = useAuth()
  const [verified, setVerified] = useState(user.isVerified)
  const [open, setOpen] = useState([])
  const [mine, setMine] = useState([])
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    try {
      const [me, o, m] = await Promise.all([api('/auth/me'), api('/bookings/open'), api('/bookings/mine')])
      setVerified(me.isVerified); setOpen(o); setMine(m)
    } catch (e) { setError(e.message) }
  }, [])
  useEffect(() => { load() }, [load])

  const act = async (id, action) => {
    setError('')
    try { await api(`/bookings/${id}/${action}`, { method: 'POST' }); await load() } catch (e) { setError(e.message) }
  }

  const active = mine.filter(b => ['Accepted', 'InProgress'].includes(b.status))
  const done = mine.filter(b => b.status === 'Completed')
  const earnings = done.reduce((s, b) => s + b.service.price, 0)

  return (
    <>
      <div className="page-head">
        <h1>My jobs</h1>
        <button className="btn btn-ghost" onClick={load}>↻ Refresh</button>
      </div>
      {!verified && <Alert type="warning">Your profile is awaiting verification. You can see open requests, but can accept jobs only after our team verifies you.</Alert>}
      <Alert>{error}</Alert>
      <div className="stats">
        <div className="stat"><span>{active.length}</span>Upcoming</div>
        <div className="stat"><span>{done.length}</span>Completed</div>
        <div className="stat"><span>{rupees(earnings)}</span>Earned</div>
      </div>

      <h2>My schedule</h2>
      {active.length === 0 && <p className="muted">No upcoming jobs. Accept one below.</p>}
      <div className="list">
        {active.map(b => (
          <JobCard key={b.id} b={b}>
            {b.status === 'Accepted' && <>
              <button className="btn" onClick={() => act(b.id, 'start')}>Start visit</button>
              <button className="btn btn-ghost" onClick={() => act(b.id, 'release')}>Can't make it</button>
            </>}
            {b.status === 'InProgress' && <button className="btn" onClick={() => act(b.id, 'complete')}>Mark completed</button>}
          </JobCard>
        ))}
      </div>

      <h2>Open requests near you</h2>
      {open.length === 0 && <p className="muted">No open requests matching your skills right now.</p>}
      <div className="list">
        {open.map(b => (
          <JobCard key={b.id} b={b}>
            <button className="btn" disabled={!verified} onClick={() => act(b.id, 'accept')}>Accept job</button>
          </JobCard>
        ))}
      </div>

      {done.length > 0 && <>
        <h2>Completed</h2>
        <div className="list">{done.map(b => <JobCard key={b.id} b={b} />)}</div>
      </>}
    </>
  )
}
