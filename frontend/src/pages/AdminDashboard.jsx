import { useCallback, useEffect, useState } from 'react'
import { api, CATEGORY_LABEL, formatDate, money } from '../api'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'

export default function AdminDashboard() {
  const [stats, setStats] = useState(null)
  const [sos, setSos] = useState([])
  const [caregivers, setCaregivers] = useState([])
  const [bookings, setBookings] = useState([])
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    try {
      const [s, a, c, b] = await Promise.all([api('/admin/stats'), api('/sos'), api('/admin/users?role=Caregiver'), api('/bookings/mine')])
      setStats(s); setSos(a); setCaregivers(c); setBookings(b)
    } catch (e) { setError(e.message) }
  }, [])
  useEffect(() => { load(); const t = setInterval(load, 15000); return () => clearInterval(t) }, [load])

  const [notice, setNotice] = useState('')
  const post = async path => { try { await api(path, { method: 'POST' }); await load() } catch (e) { setError(e.message) } }

  // CR-004: revoking returns the caregiver's accepted jobs to the open list; visits already in progress need follow-up.
  const setVerified = async (c, verified) => {
    if (!verified && !window.confirm(`Revoke ${c.fullName}? Their accepted jobs will go back to the open list.`)) return
    setError(''); setNotice('')
    try {
      const r = await api(`/admin/caregivers/${c.id}/verify?verified=${verified}`, { method: 'POST' })
      if (!verified) setNotice(`${c.fullName} revoked. ${r.returnedToOpenBookings} job(s) returned to the open list.` +
        (r.inProgressBookings > 0 ? ` ${r.inProgressBookings} visit(s) are in progress right now — please follow up.` : ''))
      await load()
    } catch (e) { setError(e.message) }
  }

  return (
    <>
      <div className="page-head">
        <h1>Operations dashboard</h1>
        <button className="btn btn-ghost" onClick={load}>↻ Refresh</button>
      </div>
      <Alert>{error}</Alert>
      {notice && <Alert type="warning">{notice}</Alert>}
      {stats && (
        <div className="stats">
          <div className="stat"><span>{stats.elders}</span>Elders</div>
          <div className="stat"><span>{stats.caregivers}</span>Caregivers</div>
          <div className="stat"><span>{stats.openBookings}</span>Open bookings</div>
          <div className="stat"><span>{stats.completedBookings}</span>Completed</div>
          {/* CR-018: revenue (GMV) per currency */}
          {stats.revenue.map(r => <div key={r.currency} className="stat"><span>{money(r)}</span>GMV ({r.currency})</div>)}
          <div className={`stat ${stats.activeSos ? 'stat-alert' : ''}`}><span>{stats.activeSos}</span>Active SOS</div>
        </div>
      )}

      <h2>🚨 SOS alerts</h2>
      {sos.length === 0 ? <p className="muted">No active alerts.</p> : (
        <div className="list">
          {sos.map(a => (
            <div key={a.id} className="card sos-alert">
              <p><b>{a.elderName}</b> · <a href={`tel:${a.elderPhone}`}>📞 {a.elderPhone}</a> · {formatDate(a.createdAt)}</p>
              <p>{a.message}</p>
              <p className="muted">📍 {a.address || 'No address'} · Emergency contact: {a.emergencyContact || '—'}</p>
              <button className="btn" onClick={() => post(`/sos/${a.id}/resolve`)}>Mark resolved</button>
            </div>
          ))}
        </div>
      )}

      <h2>Caregivers</h2>
      <div className="table-wrap">
        <table>
          <thead><tr><th>Name</th><th>Phone</th><th>Skills</th><th>About</th><th>Status</th><th></th></tr></thead>
          <tbody>
            {caregivers.map(c => (
              <tr key={c.id}>
                <td>{c.fullName}<br /><small className="muted">{c.email}</small></td>
                <td>{c.phone}</td>
                <td>{c.skills.map(s => CATEGORY_LABEL[s]).join(', ')}</td>
                <td className="muted">{c.bio}</td>
                <td>{c.isVerified ? '✅ Verified' : '⏳ Pending'}</td>
                <td>
                  <button className="btn btn-sm btn-ghost" onClick={() => setVerified(c, !c.isVerified)}>
                    {c.isVerified ? 'Revoke' : 'Verify'}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <h2>All bookings</h2>
      <div className="table-wrap">
        <table>
          <thead><tr><th>#</th><th>Service</th><th>Country</th><th>Price</th><th>Elder</th><th>Caregiver</th><th>When</th><th>Status</th><th></th></tr></thead>
          <tbody>
            {bookings.map(b => (
              <tr key={b.id}>
                <td>{b.id}</td>
                <td>{b.service.name}</td>
                <td>{b.country}</td>
                <td>{money(b.price)}</td>
                <td>{b.elderName}</td>
                <td>{b.caregiverName ?? '—'}</td>
                <td>{formatDate(b.scheduledAt)}</td>
                <td><StatusBadge status={b.status} /></td>
                <td>{['Requested', 'Accepted'].includes(b.status) &&
                  <button className="btn btn-sm btn-ghost" onClick={() => window.confirm('Cancel this booking?') && post(`/bookings/${b.id}/cancel`)}>Cancel</button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
