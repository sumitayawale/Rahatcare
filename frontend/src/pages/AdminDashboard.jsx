import { useCallback, useEffect, useState } from 'react'
import { api, CATEGORY_LABEL, formatDate, money, paidUntil } from '../api'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'

export default function AdminDashboard() {
  const [stats, setStats] = useState(null)
  const [sos, setSos] = useState([])
  const [caregivers, setCaregivers] = useState([])
  const [bookings, setBookings] = useState([])
  const [subs, setSubs] = useState([])
  const [subFilter, setSubFilter] = useState('Pending') // CR-019: plan requests waiting for payment come first
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    try {
      const [s, a, c, b, p] = await Promise.all([api('/admin/stats'), api('/sos'), api('/admin/users?role=Caregiver'), api('/bookings/mine'),
        api(`/admin/subscriptions${subFilter ? `?status=${subFilter}` : ''}`)])
      setStats(s); setSos(a); setCaregivers(c); setBookings(b); setSubs(p)
    } catch (e) { setError(e.message) }
  }, [subFilter])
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

  // CR-022: an active plan whose paid period has ended (the period end is exclusive).
  const paymentDue = p => p.status === 'Active' && p.currentPeriodEnd &&
    new Date(p.currentPeriodEnd.endsWith('Z') ? p.currentPeriodEnd : p.currentPeriodEnd + 'Z').getTime() <= Date.now()

  // CR-019: plans are paid offline; the admin activates after payment is received, or cancels.
  const setPlan = async (sub, action) => {
    const question = {
      activate: `Activate “${sub.planName}” for ${sub.elderName}? Only do this after ${money(sub.price)} has been received from ${sub.familyName}.`,
      renew: `Record next month's payment of ${money(sub.price)} from ${sub.familyName}? ${sub.elderName}'s plan will be paid one more month.`,
      cancel: `Cancel “${sub.planName}” for ${sub.elderName}? New visits will no longer be included.`,
    }[action]
    if (!window.confirm(question)) return
    setError(''); setNotice('')
    try { await api(`/admin/subscriptions/${sub.id}/${action}`, { method: 'POST' }); await load() } catch (e) { setError(e.message) }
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
          {stats.revenue.map(r => <div key={r.currency} className="stat"><span>{money(r)}</span>GMV ({r.currency}, excl. plan visits)</div>)}
          {/* CR-019 review: value of completed plan visits (paid through the plan, so not GMV) */}
          {stats.planVisitsValue.filter(v => v.amount > 0).map(v =>
            <div key={v.currency} className="stat"><span>{money(v)}</span>Plan visits value ({v.currency})</div>)}
          {/* CR-019: plan revenue is monthly and in AED, kept apart from visit GMV */}
          <div className="stat"><span>{stats.activePlans}</span>Active plans{stats.pendingPlans > 0 && ` (${stats.pendingPlans} waiting)`}</div>
          {/* CR-022: active plans whose paid period has ended */}
          <div className={`stat ${stats.paymentDuePlans ? 'stat-alert' : ''}`}><span>{stats.paymentDuePlans}</span>Payment due</div>
          <div className="stat"><span>{money(stats.planRevenuePerMonth)}</span>Plan revenue / month</div>
          <div className={`stat ${stats.activeSos ? 'stat-alert' : ''}`}><span>{stats.activeSos}</span>Active SOS</div>
        </div>
      )}

      <h2>🚨 SOS alerts</h2>
      {sos.length === 0 ? <p className="muted">No active alerts.</p> : (
        <div className="list">
          {sos.map(a => (
            <div key={a.id} className="card sos-alert">
              <p><b>{a.elderName}</b> · <a href={`tel:${a.elderPhone}`}>📞 {a.elderPhone}</a> · {formatDate(a.createdAt, a.elderCountry)}</p>
              <p>{a.message}</p>
              <p className="muted">📍 {a.address || 'No address'} · Emergency contact: {a.emergencyContact || '—'}</p>
              {a.raisedByName && <p>Raised by family: <b>{a.raisedByName}</b> · <a href={`tel:${a.raisedByPhone}`}>📞 {a.raisedByPhone}</a></p>}
              <button className="btn" onClick={() => post(`/sos/${a.id}/resolve`)}>Mark resolved</button>
            </div>
          ))}
        </div>
      )}

      <h2>Care plans</h2>
      <div className="tabs" role="group" aria-label="Show plans">
        {[['Pending', 'Waiting for payment'], ['Active', 'Active'], ['Cancelled', 'Cancelled'], ['', 'All']].map(([v, label]) => (
          <button key={label} className={subFilter === v ? 'active' : ''} aria-pressed={subFilter === v} onClick={() => setSubFilter(v)}>{label}</button>
        ))}
      </div>
      {subs.length === 0 ? <p className="muted">No plans here.</p> : (
        <div className="table-wrap">
          <table>
            <thead><tr><th>Family member</th><th>Parent</th><th>Plan</th><th>Price</th><th>Status</th><th>Paid until</th><th></th></tr></thead>
            <tbody>
              {subs.map(p => (
                <tr key={p.id}>
                  <td>{p.familyName}<br /><a href={`tel:${p.familyPhone}`}>{p.familyPhone}</a><br /><small className="muted">{p.familyEmail}</small></td>
                  <td>{p.elderName}<br /><small className="muted">{p.elderCity}</small></td>
                  <td>{p.planName}<br /><small className="muted">Requested {formatDate(p.createdAt, p.elderCountry)}</small></td>
                  <td>{money(p.price)} / month</td>
                  <td>{p.status}</td>
                  <td>{p.currentPeriodEnd ? <>{paidUntil(p.currentPeriodEnd, p.elderCountry)}
                    {paymentDue(p) && <> · <b className="payment-due">Payment due</b></>}
                    <br /><small className="muted">{p.paidMonths} month(s) paid</small></> : '—'}</td>
                  <td>
                    {p.status === 'Pending' && <button className="btn" onClick={() => setPlan(p, 'activate')}>Payment received — activate</button>}
                    {p.status === 'Active' && <button className="btn" onClick={() => setPlan(p, 'renew')}>Record next month's payment</button>}
                    {p.status !== 'Cancelled' && <button className="btn btn-ghost" onClick={() => setPlan(p, 'cancel')}>Cancel plan</button>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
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
                <td>{money(b.price)}{b.coveredByPlan && <><br /><small className="muted">Included in plan</small></>}</td>
                <td>{b.elderName}</td>
                <td>{b.caregiverName ?? (b.cancelledCaregiverName ? `${b.cancelledCaregiverName} (was assigned)` : '—')}</td>
                <td>{formatDate(b.scheduledAt, b.country)}</td>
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
