import { useCallback, useEffect, useState } from 'react'
import { api, CALLBACK_REASONS, CATEGORY_LABEL, GENDERS, dayLabel, formatDate, timeOnly, money, paidUntil } from '../api'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'
import MedicalIdView from '../components/MedicalIdView'
import ArrivalPhoto from '../components/ArrivalPhoto'
import { useConfirm } from '../components/Dialog'

export default function AdminDashboard() {
  const ask = useConfirm() // CR-034: accessible dialog instead of window.confirm
  const yes = (title, message, tone) => ask({ title, message, tone, yes: 'Yes', no: 'No, go back' })
  const [stats, setStats] = useState(null)
  const [sos, setSos] = useState([])
  const [caregivers, setCaregivers] = useState([])
  const [bookings, setBookings] = useState([])
  const [subs, setSubs] = useState([])
  const [missed, setMissed] = useState([])       // CR-027
  const [callbacks, setCallbacks] = useState([]) // CR-028
  const [missedDoses, setMissedDoses] = useState([]) // CR-030
  const [subFilter, setSubFilter] = useState('Pending') // CR-019: plan requests waiting for payment come first
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    try {
      const [s, a, c, b, p] = await Promise.all([api('/admin/stats'), api('/sos'), api('/admin/users?role=Caregiver'), api('/bookings/mine'),
        api(`/admin/subscriptions${subFilter ? `?status=${subFilter}` : ''}`)])
      const [m, cb, md] = await Promise.all([api('/admin/checkins/missed'), api('/admin/callbacks'), api('/admin/medicines/missed')])
      setStats(s); setSos(a); setCaregivers(c); setBookings(b); setSubs(p); setMissed(m); setCallbacks(cb); setMissedDoses(md)
    } catch (e) { setError(e.message) }
  }, [subFilter])
  useEffect(() => { load(); const t = setInterval(load, 15000); return () => clearInterval(t) }, [load])

  const [notice, setNotice] = useState('')
  const post = async path => { try { await api(path, { method: 'POST' }); await load() } catch (e) { setError(e.message) } }

  const setGender = async (c, gender) => {
    setError(''); setNotice('')
    try { await api(`/admin/caregivers/${c.id}/gender`, { method: 'PUT', body: { gender } }); await load() } catch (e) { setError(e.message) }
  }

  // CR-004: revoking returns the caregiver's accepted jobs to the open list; visits already in progress need follow-up.
  const setVerified = async (c, verified) => {
    if (!verified && !await yes(`Revoke ${c.fullName}?`, 'Their accepted jobs will go back to the open list.', 'danger')) return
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
    if (!await yes('Please confirm', question, action === 'cancel' ? 'danger' : undefined)) return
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
              {/* CR-029: the elder's Medical ID, at hand in an emergency */}
              <details className="medical" open={!!a.medicalId?.updatedAt}>
                <summary>🩺 Medical ID</summary>
                <MedicalIdView medical={a.medicalId} />
              </details>
              <button className="btn" onClick={() => post(`/sos/${a.id}/resolve`)}>Mark resolved</button>
            </div>
          ))}
        </div>
      )}

      {/* CR-027: worked out when this page loads (no background job); refreshed every 15 s */}
      {/* CR-030: worked out on each refresh, like missed check-ins */}
      <h2>💊 Missed medicines (today and yesterday)</h2>
      {missedDoses.length === 0 ? <p className="muted">No missed doses today.</p> : (
        <div className="list">
          {missedDoses.map(m => (
            <div key={m.elderId} className="card sos-alert">
              <p><b>{m.elderName}</b> · <a href={`tel:${m.elderPhone}`}>📞 {m.elderPhone}</a></p>
              <p>Missed: {m.missed.map(d => `${d.name} at ${timeOnly(d.dueAt, m.country)}${dayLabel(d.localDate, m.country) === 'today' ? '' : ` (${dayLabel(d.localDate, m.country)})`}`).join(', ')}</p>
              {m.familyName && <p>Family: <b>{m.familyName}</b> · <a href={`tel:${m.familyPhone}`}>📞 {m.familyPhone}</a></p>}
            </div>
          ))}
        </div>
      )}

      <h2>⏰ Missed daily check-ins</h2>
      {missed.length === 0 ? <p className="muted">No missed check-ins waiting.</p> : (
        <div className="list">
          {missed.map(m => (
            <div key={`${m.elderId}-${m.localDate}`} className="card sos-alert">
              <p><b>{m.elderName}</b> · <a href={`tel:${m.elderPhone}`}>📞 {m.elderPhone}</a> · missed {dayLabel(m.localDate, m.country)}, due {formatDate(m.deadlineUtc, m.country)}</p>
              <p className="muted">📍 {m.address || 'No address'} · Emergency contact: {m.emergencyContact || '—'}</p>
              {m.familyName && <p>Family: <b>{m.familyName}</b> · <a href={`tel:${m.familyPhone}`}>📞 {m.familyPhone}</a></p>}
              <div className="row">
                <button className="btn" onClick={async () => await yes('Called — all fine?', `You spoke to ${m.elderName} and all is fine?`) &&
                  post(`/admin/checkins/missed/${m.elderId}/ok?day=${m.localDate}`)}>Called — all fine</button>
                <button className="btn btn-sos" onClick={async () => await yes('Escalate to SOS?', `Raise an SOS alert for ${m.elderName}?`, 'danger') &&
                  post(`/admin/checkins/missed/${m.elderId}/escalate?day=${m.localDate}`)}>Escalate to SOS</button>
              </div>
            </div>
          ))}
        </div>
      )}

      {/* CR-028 */}
      <h2>📞 Call-back requests</h2>
      {callbacks.length === 0 ? <p className="muted">No one is waiting for a call.</p> : (
        <div className="table-wrap">
          <table>
            <thead><tr><th>When</th><th>Call</th><th>About</th><th>Reason</th><th><span className="sr-only">Actions</span></th></tr></thead>
            <tbody>
              {callbacks.map(c => (
                <tr key={c.id}>
                  <td>{formatDate(c.createdAt, c.country)}</td>
                  <td>{c.requestedByName} <small className="muted">({c.requestedByRole === 'Family' ? 'family' : 'elder'})</small><br />
                    <a href={`tel:${c.requestedByPhone}`}>📞 {c.requestedByPhone}</a></td>
                  <td>{c.elderName ? <>Parent: <b>{c.elderName}</b></> : '—'}</td>
                  <td>{CALLBACK_REASONS[c.reason] ?? c.reason}</td>
                  <td><button className="btn" onClick={() => post(`/admin/callbacks/${c.id}/done`)}>Done</button></td>
                </tr>
              ))}
            </tbody>
          </table>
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
            <thead><tr><th>Family member</th><th>Parent</th><th>Plan</th><th>Price</th><th>Status</th><th>Paid until</th><th><span className="sr-only">Actions</span></th></tr></thead>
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
          <thead><tr><th>Name</th><th>Phone</th><th>Skills</th><th>Gender</th><th>About</th><th>Status</th><th><span className="sr-only">Actions</span></th></tr></thead>
          <tbody>
            {caregivers.map(c => (
              <tr key={c.id}>
                <td>{c.fullName}<br /><small className="muted">{c.email}</small></td>
                <td>{c.phone}</td>
                <td>{c.skills.map(s => CATEGORY_LABEL[s]).join(', ')}</td>
                {/* CR-032: no caregiver profile page yet, so the team updates it here */}
                <td><select aria-label={`Gender of ${c.fullName}`} value={c.gender ?? 'PreferNotToSay'} onChange={e => setGender(c, e.target.value)}>
                  {Object.entries(GENDERS).map(([v, t]) => <option key={v} value={v}>{t}</option>)}</select></td>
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
          <thead><tr><th>#</th><th>Service</th><th>Country</th><th>Price</th><th>Elder</th><th>Caregiver</th><th>When</th><th>Status</th><th><span className="sr-only">Actions</span></th></tr></thead>
          <tbody>
            {bookings.map(b => (
              <tr key={b.id}>
                <td>{b.id}</td>
                <td>{b.service.name}</td>
                <td>{b.country}</td>
                <td>{money(b.price)}{b.coveredByPlan && <><br /><small className="muted">Included in plan</small></>}</td>
                <td>{b.elderName}</td>
                <td>{b.caregiverName ?? (b.cancelledCaregiverName ? `${b.cancelledCaregiverName} (was assigned)` : '—')}
                  {/* CR-031: arrival, selfie and (admin-only) location */}
                  {b.arrivedAt && <><br /><small>Arrived {timeOnly(b.arrivedAt, b.country)}
                    {b.hasArrivalPhoto && <> · <details style={{ display: 'inline' }}><summary>photo</summary><ArrivalPhoto bookingId={b.id} alt="Caregiver on arrival" /></details></>}
                    {b.arrivalLocation && <> · 📍 {b.arrivalLocation.latitude.toFixed(5)}, {b.arrivalLocation.longitude.toFixed(5)}
                      {b.arrivalLocation.accuracyMeters != null && ` (±${Math.round(b.arrivalLocation.accuracyMeters)} m)`}</>}</small></>}</td>
                <td>{formatDate(b.scheduledAt, b.country)}</td>
                <td><StatusBadge status={b.status} /></td>
                <td>{['Requested', 'Accepted'].includes(b.status) &&
                  <button className="btn btn-sm btn-ghost" onClick={async () => await yes('Cancel this booking?', `${b.service.name} for ${b.elderName}.`, 'danger') && post(`/bookings/${b.id}/cancel`)}>Cancel</button>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
