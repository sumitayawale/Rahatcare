import { useCallback, useEffect, useMemo, useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import { api, CALLBACK_REASONS, CATEGORY_LABEL, GENDERS, dayLabel, formatDate, timeOnly, money, paidUntil, parseUtc, phoneIn, priceText } from '../api'
import { formatPhone } from '../phone'
import { RELATION_WORD } from '../components/EmergencyContactFields'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'
import MedicalIdView from '../components/MedicalIdView'
import ArrivalPhoto from '../components/ArrivalPhoto'
import Icon, { CategoryTile, IconTile } from '../components/Icon'
import { useConfirm } from '../components/Dialog'
import { Avatar, Chip, EmptyState, Skeleton, elapsed, useSingleFlight } from '../components/ui'

const TABS = [['alerts', 'Alerts', 'alert'], ['plans', 'Care plans', 'shield'], ['caregivers', 'Caregivers', 'hands'], ['bookings', 'Bookings', 'calendar'], ['overview', 'Overview', 'chart']]
const PLAN_FILTERS = [['Pending', 'Waiting for payment'], ['Active', 'Active'], ['PaymentDue', 'Payment due'], ['Cancelled', 'Cancelled'], ['', 'All']]
const BOOKING_STATUS = [['', 'All'], ['Requested', 'Finding a caregiver'], ['Accepted', 'Caregiver assigned'], ['InProgress', 'In progress'], ['Completed', 'Completed'], ['Cancelled', 'Cancelled']]
const PLAN_STATUS = { Pending: ['warn', 'clock', 'Waiting for payment'], Active: ['ok', 'shield', 'Active'], Cancelled: ['neutral', 'close', 'Cancelled'] }
const lower = s => (s ?? '').toLowerCase()

/** A call button for a phone number (nothing if there is none). */
function CallButton({ phone, label, tone = '' }) {
  if (!phone) return null
  return <a className={`btn btn-lg ${tone}`} href={`tel:${phone}`}><Icon name="phone" />{label}<span className="sr-only">, {formatPhone(phone)}</span></a>
}

/**
 * CR-038: "Call emergency contact (Ravi, son)" from the structured contact; for old free-text contacts, the number
 * found in the text (as before). Not shown again when the contact is the family member who already has a Call button.
 */
function EmergencyCallButton({ details, legacy, familyShown }) {
  if (details?.phone) {
    if (familyShown && details.relation === 'Family') return null
    return <CallButton phone={details.phone} tone="btn-ghost"
      label={`Call emergency contact (${details.name}${RELATION_WORD[details.relation] ? `, ${RELATION_WORD[details.relation]}` : ''})`} />
  }
  return <CallButton phone={phoneIn(legacy)} label="Call emergency contact" tone="btn-ghost" />
}

/** Same card shape for every alert: icon, title, meta line, body, actions. */
function AlertCard({ tone, icon, title, meta, children, actions }) {
  return (
    <article className={`card alert-card alert-card-${tone}`}>
      <div className="alert-card-head">
        <IconTile name={icon} tone={tone === 'danger' ? 'sos' : 'accent'} />
        <div style={{ flex: 1, minWidth: 0 }}><h3>{title}</h3>{meta && <p className="muted" style={{ margin: 0 }}>{meta}</p>}</div>
      </div>
      {children}
      {actions && <div className="row">{actions}</div>}
    </article>
  )
}

function SectionTitle({ icon, tone, title, count }) {
  return <h2 className="admin-section"><IconTile name={icon} tone={tone} />{title}{count != null && <span className="count-badge">{count}</span>}</h2>
}

/**
 * CR-035: the operations dashboard as tabs with count badges (#alerts, #plans, #caregivers, #bookings, #overview).
 * Same API calls, refresh every 15 s, "last updated" time, and the open-alert count in the tab title (passive only).
 */
export default function AdminDashboard() {
  const ask = useConfirm() // CR-034: accessible dialog instead of window.confirm
  const once = useSingleFlight() // per action key: a double tap on the same action sends one request; Refresh is never blocked
  const location = useLocation(), navigate = useNavigate()
  const tab = TABS.some(t => `#${t[0]}` === location.hash) ? location.hash.slice(1) : 'alerts'
  const [stats, setStats] = useState(null)
  const [sos, setSos] = useState(null)
  const [caregivers, setCaregivers] = useState([])
  const [bookings, setBookings] = useState([])
  const [subs, setSubs] = useState([])
  const [missed, setMissed] = useState([])       // CR-027
  const [callbacks, setCallbacks] = useState([]) // CR-028
  const [missedDoses, setMissedDoses] = useState([]) // CR-030
  const [phonesToFix, setPhonesToFix] = useState([]) // CR-038
  const [subFilter, setSubFilter] = useState('Pending') // CR-019: plan requests waiting for payment come first
  const [cgQuery, setCgQuery] = useState(''), [cgFilter, setCgFilter] = useState(''), [cgSkill, setCgSkill] = useState('')
  const [bkQuery, setBkQuery] = useState(''), [bkStatus, setBkStatus] = useState(''), [bkCountry, setBkCountry] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [updatedAt, setUpdatedAt] = useState(null)
  const [now, setNow] = useState(() => Date.now())

  const load = useCallback(async () => {
    try {
      const status = subFilter === 'PaymentDue' ? 'Active' : subFilter // payment due = active plans whose paid period ended
      const [s, a, c, b, p] = await Promise.all([api('/admin/stats'), api('/sos'), api('/admin/users?role=Caregiver'), api('/bookings/mine'),
        api(`/admin/subscriptions${status ? `?status=${status}` : ''}`)])
      const [m, cb, md, pf] = await Promise.all([api('/admin/checkins/missed'), api('/admin/callbacks'), api('/admin/medicines/missed'), api('/admin/phones-to-fix')])
      setStats(s); setSos(a); setCaregivers(c); setBookings(b); setSubs(p); setMissed(m); setCallbacks(cb); setMissedDoses(md); setPhonesToFix(pf)
      setUpdatedAt(new Date()); setNow(Date.now())
    } catch (e) { setError(e.message) }
  }, [subFilter])
  useEffect(() => { load(); const t = setInterval(load, 15000); return () => clearInterval(t) }, [load])

  const alertCount = (sos?.length ?? 0) + missed.length + missedDoses.length + callbacks.length
  // Passive only: the number of open alerts in the browser tab title (no sound, no notifications).
  useEffect(() => {
    const before = document.title
    document.title = alertCount > 0 ? `(${alertCount}) RahatCare Admin` : 'RahatCare Admin'
    return () => { document.title = before }
  }, [alertCount])

  // Always reload afterwards, so the screen shows what really happened even when the action failed.
  const post = async path => { try { await api(path, { method: 'POST' }) } catch (e) { setError(e.message) } await load() }
  /** Confirm, then act — guarded so a double tap opens one dialog and sends one request. */
  const confirmThen = (key, question, run) => once(key, async () => {
    if (!await ask({ yes: 'Yes', no: 'No, go back', ...question })) return
    setError(''); setNotice('')
    await run()
  })

  const setGender = (c, gender) => once(`gender-${c.id}`, async () => {
    setError(''); setNotice('')
    try { await api(`/admin/caregivers/${c.id}/gender`, { method: 'PUT', body: { gender } }); await load() } catch (e) { setError(e.message) }
  })
  // CR-004: revoking returns the caregiver's accepted jobs to the open list; visits already in progress need follow-up.
  const setVerified = (c, verified) => confirmThen(`verify-${c.id}`, verified
    ? { icon: 'badge', title: `Verify ${c.fullName}?`, message: 'They will be able to see and accept open jobs.', yes: 'Yes, verify' }
    : { tone: 'danger', icon: 'badge', title: `Revoke ${c.fullName}?`, message: 'Their accepted jobs will go back to the open list.', yes: 'Yes, revoke' },
  async () => {
    try {
      const r = await api(`/admin/caregivers/${c.id}/verify?verified=${verified}`, { method: 'POST' })
      if (!verified) setNotice(`${c.fullName} revoked. ${r.returnedToOpenBookings} job(s) returned to the open list.` +
        (r.inProgressBookings > 0 ? ` ${r.inProgressBookings} visit(s) are in progress right now — please follow up.` : ''))
      await load()
    } catch (e) { setError(e.message) }
  })

  // CR-022: an active plan whose paid period has ended (the period end is exclusive).
  const paymentDue = p => p.status === 'Active' && p.currentPeriodEnd && parseUtc(p.currentPeriodEnd).getTime() <= Date.now()
  // CR-019: plans are paid offline; the admin activates after payment is received, or cancels.
  const setPlan = (sub, action) => confirmThen(`plan-${sub.id}`, {
    tone: action === 'cancel' ? 'danger' : undefined, icon: 'shield', title: 'Please confirm',
    message: {
      activate: `Activate “${sub.planName}” for ${sub.elderName}? Only do this after ${money(sub.price)} has been received from ${sub.familyName}.`,
      renew: `Record next month's payment of ${money(sub.price)} from ${sub.familyName}? ${sub.elderName}'s plan will be paid one more month.`,
      cancel: `Cancel “${sub.planName}” for ${sub.elderName}? New visits will no longer be included.`,
    }[action],
    yes: { activate: 'Yes, activate', renew: 'Yes, record payment', cancel: 'Yes, cancel the plan' }[action],
  }, () => post(`/admin/subscriptions/${sub.id}/${action}`))

  // ---------- derived lists ----------
  const shownSubs = subFilter === 'PaymentDue' ? subs.filter(paymentDue) : subs
  const unverified = caregivers.filter(c => !c.isVerified).length
  const shownCaregivers = caregivers.filter(c => (!cgFilter || (cgFilter === 'Verified') === c.isVerified) && (!cgSkill || c.skills.includes(cgSkill))
    && (!cgQuery || [c.fullName, c.email, c.phone].some(v => lower(v).includes(lower(cgQuery)))))
  const shownBookings = bookings.filter(b => (!bkStatus || b.status === bkStatus) && (!bkCountry || b.country === bkCountry)
    && (!bkQuery || [String(b.id), b.service.name, b.elderName, b.caregiverName].some(v => lower(v).includes(lower(bkQuery)))))
  const missedByElder = useMemo(() => Object.values(missed.reduce((acc, m) => { (acc[m.elderId] ??= { ...m, days: [] }).days.push(m); return acc }, {})), [missed])
  const badges = { alerts: alertCount, plans: (stats?.pendingPlans ?? 0) + (stats?.paymentDuePlans ?? 0), caregivers: unverified, bookings: stats?.openBookings ?? null, overview: null }
  const cancelBooking = b => confirmThen(`cancel-${b.id}`, { tone: 'danger', icon: 'calendar', title: 'Cancel this booking?', message: `${b.service.name} for ${b.elderName}, ${formatDate(b.scheduledAt, b.country)}.`, yes: 'Yes, cancel it' },
    () => post(`/bookings/${b.id}/cancel`))

  const arrival = b => b.arrivedAt && <span className="small">Arrived {timeOnly(b.arrivedAt, b.country)}
    {/* CR-031: selfie (on request) and admin-only location */}
    {b.hasArrivalPhoto && <details className="inline-details"><summary>Arrival photo</summary><ArrivalPhoto bookingId={b.id} alt="Caregiver on arrival" /></details>}
    {b.arrivalLocation && <span className="muted"> · <Icon name="location" size={18} /> {b.arrivalLocation.latitude.toFixed(5)}, {b.arrivalLocation.longitude.toFixed(5)}
      {b.arrivalLocation.accuracyMeters != null && ` (±${Math.round(b.arrivalLocation.accuracyMeters)} m)`}</span>}</span>
  const caregiverOf = b => b.caregiverName ?? (b.cancelledCaregiverName ? `${b.cancelledCaregiverName} (was assigned)` : '—')

  return (
    <>
      <div className="page-head">
        <div>
          <h1>Operations</h1>
          <p className="muted" style={{ margin: 0 }}>{updatedAt ? <>Last updated {updatedAt.toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' })} · refreshes every 15 seconds</> : 'Loading…'}</p>
        </div>
        <button className="btn btn-ghost" onClick={load}><Icon name="refresh" />Refresh</button>
      </div>

      <nav className="admin-tabs" aria-label="Dashboard sections">
        {TABS.map(([id, label, icon]) => (
          <a key={id} href={`#${id}`} aria-current={tab === id ? 'page' : undefined} onClick={e => { e.preventDefault(); navigate({ hash: id }, { replace: true }) }}>
            <Icon name={icon} size={22} />{label}
            {badges[id] != null && badges[id] > 0 && <span className={`count-badge ${id === 'alerts' ? 'count-danger' : ''}`}>{badges[id]}<span className="sr-only"> {id === 'alerts' ? 'open' : id === 'caregivers' ? 'unverified' : id === 'bookings' ? 'open' : 'waiting'}</span></span>}
          </a>
        ))}
      </nav>
      <Alert>{error}</Alert>
      {notice && <Alert type="warning">{notice}</Alert>}

      {tab === 'alerts' && <section aria-labelledby="alerts-title">
        <h2 id="alerts-title" className="sr-only">Alerts</h2>
        {sos === null && <Skeleton height={240} />}
        {sos && alertCount === 0 && <EmptyState icon="checkCircle" title="No open alerts — all quiet ✓">SOS alerts, missed “I'm OK” check-ins, missed medicines and call-back requests show here.</EmptyState>}

        {sos?.length > 0 && <>
          <SectionTitle icon="sos" tone="sos" title="SOS alerts" count={sos.length} />
          <div className="list">
            {sos.map(a => {
              return (
                <AlertCard key={a.id} tone="danger" icon="sos" title={a.elderName}
                  meta={<><b className="elapsed">{elapsed(a.createdAt, now)}</b> · {formatDate(a.createdAt, a.elderCountry)}{a.raisedByName && <> · raised by family: <b>{a.raisedByName}</b></>}</>}
                  actions={<button className="btn btn-lg btn-ok-ghost" onClick={() => confirmThen(`sos-${a.id}`, { tone: 'ok', icon: 'checkCircle', title: `Mark ${a.elderName}'s SOS resolved?`,
                    message: 'Only when you have spoken to them or their family and they are safe.', yes: 'Yes, resolved' }, () => post(`/sos/${a.id}/resolve`))}>
                    <Icon name="check" />Mark resolved</button>}>
                  {a.message && <p style={{ margin: 0 }}>{a.message}</p>}
                  <div className="call-row">
                    <CallButton phone={a.elderPhone} label={`Call ${a.elderName}`} tone="btn-sos" />
                    <CallButton phone={a.raisedByPhone} label={`Call ${a.raisedByName} (family)`} />
                    <EmergencyCallButton details={a.emergencyContactDetails} legacy={a.emergencyContact} familyShown={!!a.raisedByPhone} />
                  </div>
                  <p className="job-line"><Icon name="location" size={22} /><span>{a.address || 'No address'}</span></p>
                  <p className="job-line"><Icon name="family" size={22} /><span>Emergency contact: {a.emergencyContact || '—'}</span></p>
                  {/* CR-029: the elder's Medical ID, at hand in an emergency */}
                  <details className="card fold" open={!!a.medicalId?.updatedAt}>
                    <summary><Icon name="heart" size={24} />Health card (Medical ID)</summary>
                    <div className="fold-body"><MedicalIdView medical={a.medicalId} /></div>
                  </details>
                </AlertCard>
              )
            })}
          </div>
        </>}

        {/* CR-027: worked out when this page loads (no background job); refreshed every 15 s */}
        {missedByElder.length > 0 && <>
          <SectionTitle icon="clock" tone="accent" title="Missed “I'm OK” check-ins" count={missed.length} />
          <div className="list">
            {missedByElder.map(m => (
              <AlertCard key={m.elderId} tone="warn" icon="clock" title={m.elderName} meta={m.address || 'No address'}>
                <div className="call-row">
                  <CallButton phone={m.elderPhone} label={`Call ${m.elderName}`} />
                  <CallButton phone={m.familyPhone} label={`Call ${m.familyName} (family)`} tone="btn-ghost" />
                  <EmergencyCallButton details={m.emergencyContactDetails} legacy={m.emergencyContact} familyShown={!!m.familyPhone} />
                </div>
                <p className="job-line"><Icon name="family" size={22} /><span>Emergency contact: {m.emergencyContact || '—'}</span></p>
                <ul className="day-list">
                  {m.days.map(d => (
                    <li key={d.localDate}>
                      <span><b>Missed {dayLabel(d.localDate, d.country)}</b> · due {formatDate(d.deadlineUtc, d.country)}</span>
                      <div className="row">
                        <button className="btn" onClick={() => confirmThen(`missed-${m.elderId}-${d.localDate}`, { tone: 'ok', icon: 'checkCircle', title: 'Called — all fine?', message: `You spoke to ${m.elderName} and all is fine?`, yes: 'Yes, all fine' },
                          () => post(`/admin/checkins/missed/${m.elderId}/ok?day=${d.localDate}`))}>Called — all fine</button>
                        <button className="btn btn-sos" onClick={() => confirmThen(`missed-${m.elderId}-${d.localDate}`, { tone: 'danger', icon: 'sos', title: 'Escalate to SOS?', message: `Raise an SOS alert for ${m.elderName}?`, yes: 'Yes, raise SOS' },
                          () => post(`/admin/checkins/missed/${m.elderId}/escalate?day=${d.localDate}`))}>Escalate to SOS</button>
                      </div>
                    </li>
                  ))}
                </ul>
              </AlertCard>
            ))}
          </div>
        </>}

        {/* CR-030: worked out on each refresh, like missed check-ins */}
        {missedDoses.length > 0 && <>
          <SectionTitle icon="pill" tone="accent" title="Missed medicines (today and yesterday)" count={missedDoses.length} />
          <div className="list">
            {missedDoses.map(m => (
              <AlertCard key={m.elderId} tone="warn" icon="pill" title={m.elderName}>
                <ul className="dose-chips">
                  {m.missed.map(d => <li key={`${d.medicineId}-${d.localDate}-${d.time}`}><Chip tone="warn" icon="pill">{d.name} at {timeOnly(d.dueAt, m.country)}
                    {dayLabel(d.localDate, m.country) === 'today' ? '' : ` (${dayLabel(d.localDate, m.country)})`}</Chip></li>)}
                </ul>
                <div className="call-row">
                  <CallButton phone={m.elderPhone} label={`Call ${m.elderName}`} />
                  <CallButton phone={m.familyPhone} label={`Call ${m.familyName} (family)`} tone="btn-ghost" />
                </div>
              </AlertCard>
            ))}
          </div>
        </>}

        {/* CR-028 */}
        {callbacks.length > 0 && <>
          <SectionTitle icon="phone" tone="accent" title="Call-back requests" count={callbacks.length} />
          <div className="list">
            {callbacks.map(c => (
              <AlertCard key={c.id} tone="info" icon="phone" title={`${c.requestedByName} (${c.requestedByRole === 'Family' ? 'family' : 'elder'})`}
                meta={<><b className="elapsed">{elapsed(c.createdAt, now)}</b> · {formatDate(c.createdAt, c.country)}</>}
                actions={<>
                  <CallButton phone={c.requestedByPhone} label={`Call ${c.requestedByName}`} />
                  <button className="btn btn-lg btn-ghost" onClick={() => once(`callback-${c.id}`, () => post(`/admin/callbacks/${c.id}/done`))}><Icon name="check" />Done</button>
                </>}>
                <div className="chips">
                  <Chip tone="info" icon="chat">{CALLBACK_REASONS[c.reason] ?? c.reason}</Chip>
                  {c.elderName && <Chip icon="user">About {c.elderName}</Chip>}
                </div>
              </AlertCard>
            ))}
          </div>
        </>}
      </section>}

      {tab === 'plans' && <section aria-labelledby="plans-title">
        <h2 id="plans-title" className="sr-only">Care plans</h2>
        <div className="tabs" role="group" aria-label="Show plans">
          {PLAN_FILTERS.map(([v, label]) => <button key={label} type="button" className="pill" aria-pressed={subFilter === v} onClick={() => setSubFilter(v)}>{label}</button>)}
        </div>
        {shownSubs.length === 0 && <EmptyState icon="shield" title="No plans here">Plans that families request show here. Change the filter to see others.</EmptyState>}
        <div className="grid2">
          {shownSubs.map(p => {
            const [tone, icon, label] = paymentDue(p) ? ['danger', 'alert', 'Payment due'] : PLAN_STATUS[p.status] ?? ['neutral', 'info', p.status]
            return (
              <article key={p.id} className={`card plan-card ${paymentDue(p) ? 'plan-due' : ''}`} aria-labelledby={`plan-${p.id}`}>
                <div className="alert-card-head">
                  <Avatar name={p.elderName} />
                  <div style={{ flex: 1, minWidth: 0 }}><h3 id={`plan-${p.id}`}>{p.elderName}</h3><p className="muted" style={{ margin: 0 }}>{p.elderCity} · {p.planName}</p></div>
                  <Chip tone={tone} icon={icon}>{label}</Chip>
                </div>
                <dl className="kv">
                  <dt>Family</dt><dd>{p.familyName}<br /><span className="small muted">{p.familyEmail}</span></dd>
                  <dt>Price</dt><dd>{money(p.price)} a month</dd>
                  <dt>Paid until</dt><dd>{p.currentPeriodEnd ? <>{paidUntil(p.currentPeriodEnd, p.elderCountry)} · {p.paidMonths} month(s) paid</> : '—'}</dd>
                  <dt>Requested</dt><dd>{formatDate(p.createdAt, p.elderCountry)}</dd>
                </dl>
                <div className="row">
                  <CallButton phone={p.familyPhone} label={`Call ${p.familyName}`} tone="btn-ghost" />
                  {p.status === 'Pending' && <button className="btn btn-lg" onClick={() => setPlan(p, 'activate')}><Icon name="check" />Payment received — activate</button>}
                  {p.status === 'Active' && <button className="btn btn-lg" onClick={() => setPlan(p, 'renew')}><Icon name="money" />Record next month's payment</button>}
                  {p.status !== 'Cancelled' && <button className="btn btn-lg btn-danger-ghost" onClick={() => setPlan(p, 'cancel')}><Icon name="close" />Cancel plan</button>}
                </div>
              </article>
            )
          })}
        </div>
      </section>}

      {tab === 'caregivers' && <section aria-labelledby="cg-title">
        <h2 id="cg-title" className="sr-only">Caregivers</h2>
        <div className="filters">
          <label className="search"><Icon name="search" size={24} /><span className="sr-only">Search caregivers by name, phone or email</span>
            <input type="search" placeholder="Search name, phone or email" value={cgQuery} onChange={e => setCgQuery(e.target.value)} /></label>
          <div className="tabs" role="group" aria-label="Verification">
            {[['', 'All'], ['Unverified', `Unverified${unverified ? ` (${unverified})` : ''}`], ['Verified', 'Verified']].map(([v, label]) =>
              <button key={v} type="button" className="pill" aria-pressed={cgFilter === v} onClick={() => setCgFilter(v)}>{label}</button>)}
          </div>
          <div className="tabs" role="group" aria-label="Skill">
            {[['', 'Any skill'], ...Object.entries(CATEGORY_LABEL)].map(([v, label]) =>
              <button key={v} type="button" className="pill" aria-pressed={cgSkill === v} onClick={() => setCgSkill(v)}>{label}</button>)}
          </div>
        </div>
        <p className="muted" role="status">{shownCaregivers.length} of {caregivers.length} caregivers</p>
        <div className="grid2">
          {shownCaregivers.map(c => (
            <article key={c.id} className="card cg-card" aria-labelledby={`cg-${c.id}`}>
              <div className="alert-card-head">
                <Avatar name={c.fullName} tone="teal" />
                <div style={{ flex: 1, minWidth: 0 }}><h3 id={`cg-${c.id}`}>{c.fullName}</h3><p className="muted small" style={{ margin: 0, overflowWrap: 'anywhere' }}>{c.email} · {formatPhone(c.phone)}</p></div>
                {c.isVerified ? <Chip tone="ok" icon="badge">Verified</Chip> : <Chip tone="warn" icon="clock">Not verified</Chip>}
                {c.phoneNeedsFixing && <Chip tone="danger" icon="phone">Phone number to fix</Chip>}
              </div>
              <div className="chips">{c.skills.map(s => <Chip key={s} tone="primary">{CATEGORY_LABEL[s] ?? s}</Chip>)}</div>
              {c.bio && <p className="muted" style={{ margin: 0 }}>{c.bio}</p>}
              <div className="row" style={{ alignItems: 'flex-end' }}>
                {/* CR-032: no caregiver profile page yet, so the team updates it here */}
                <label className="field" style={{ flex: '1 1 12rem' }}>Gender <span className="hint">used only for “women only” visits</span>
                  <select value={c.gender ?? 'PreferNotToSay'} onChange={e => setGender(c, e.target.value)}>
                    {Object.entries(GENDERS).map(([v, t]) => <option key={v} value={v}>{t}</option>)}</select></label>
                <button className={`btn btn-lg ${c.isVerified ? 'btn-danger-ghost' : ''}`} onClick={() => setVerified(c, !c.isVerified)}>
                  <Icon name={c.isVerified ? 'close' : 'badge'} />{c.isVerified ? 'Revoke' : 'Verify'}<span className="sr-only"> {c.fullName}</span></button>
              </div>
            </article>
          ))}
        </div>
      </section>}

      {tab === 'bookings' && <section aria-labelledby="bk-title">
        <h2 id="bk-title" className="sr-only">Bookings</h2>
        <div className="filters">
          <label className="search"><Icon name="search" size={24} /><span className="sr-only">Search bookings by number, service, elder or caregiver</span>
            <input type="search" placeholder="Search #, service, elder or caregiver" value={bkQuery} onChange={e => setBkQuery(e.target.value)} /></label>
          <div className="tabs" role="group" aria-label="Status">
            {BOOKING_STATUS.map(([v, label]) => <button key={v} type="button" className="pill" aria-pressed={bkStatus === v} onClick={() => setBkStatus(v)}>{label}</button>)}
          </div>
          <div className="tabs" role="group" aria-label="Country">
            {[['', 'All countries'], ['India', 'India'], ['UAE', 'UAE']].map(([v, label]) => <button key={v} type="button" className="pill" aria-pressed={bkCountry === v} onClick={() => setBkCountry(v)}>{label}</button>)}
          </div>
        </div>
        <p className="muted" role="status">{shownBookings.length} of {bookings.length} bookings</p>
        {/* desktop: a table with a sticky header; phones: the same rows as cards (no sideways scroll) */}
        <div className="table-wrap table-sticky only-wide">
          <table>
            <caption className="sr-only">Bookings</caption>
            <thead><tr><th scope="col">#</th><th scope="col">Service</th><th scope="col">When</th><th scope="col">Elder</th><th scope="col">Caregiver</th><th scope="col">Price</th><th scope="col">Status</th><th scope="col"><span className="sr-only">Actions</span></th></tr></thead>
            <tbody>
              {shownBookings.map(b => (
                <tr key={b.id}>
                  <td>{b.id}</td>
                  <td>{b.service.name}<br /><span className="small muted">{b.country}</span></td>
                  <td>{formatDate(b.scheduledAt, b.country)}</td>
                  <td>{b.elderName}</td>
                  <td>{caregiverOf(b)}{b.arrivedAt && <><br />{arrival(b)}</>}</td>
                  <td>{priceText(b)}</td>
                  <td><StatusBadge status={b.status} /></td>
                  <td>{['Requested', 'Accepted'].includes(b.status) && <button className="btn btn-sm btn-danger-ghost" onClick={() => cancelBooking(b)}>Cancel<span className="sr-only"> booking {b.id}</span></button>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <div className="list only-narrow">
          {shownBookings.map(b => (
            <article key={b.id} className="card job" aria-labelledby={`bk-${b.id}`}>
              <div className="visit-head">
                <CategoryTile category={b.service.category} />
                <div className="grow"><h3 id={`bk-${b.id}`}>#{b.id} {b.service.name}</h3><p className="visit-when" style={{ margin: 0 }}>{formatDate(b.scheduledAt, b.country)}</p></div>
                <StatusBadge status={b.status} />
              </div>
              <dl className="kv">
                <dt>Elder</dt><dd>{b.elderName} · {b.country}</dd>
                <dt>Caregiver</dt><dd>{caregiverOf(b)}{b.arrivedAt && <><br />{arrival(b)}</>}</dd>
                <dt>Price</dt><dd>{priceText(b)}</dd>
              </dl>
              {['Requested', 'Accepted'].includes(b.status) && <button className="btn btn-lg btn-danger-ghost" onClick={() => cancelBooking(b)}><Icon name="close" />Cancel booking</button>}
            </article>
          ))}
        </div>
      </section>}

      {tab === 'overview' && <section aria-labelledby="ov-title">
        <h2 id="ov-title" className="sr-only">Overview</h2>
        {!stats ? <Skeleton height={300} /> : (
          <div className="overview">
            <OverviewCard icon="family" title="People" rows={[['Elders', stats.elders], ['Caregivers', stats.caregivers], ['Waiting for verification', stats.pendingVerifications, stats.pendingVerifications > 0]]} />
            <OverviewCard icon="calendar" title="Bookings" rows={[['Open', stats.openBookings], ['Completed', stats.completedBookings]]} />
            {/* CR-018: revenue (GMV) per currency, never added across currencies */}
            <OverviewCard icon="money" tone="accent" title="Visit revenue (GMV)" note="Excludes care plan visits."
              rows={[...stats.revenue.map(r => [`${r.currency}`, money(r)]),
                ...stats.planVisitsValue.filter(v => v.amount > 0).map(v => [`Plan visits value (${v.currency})`, money(v)])]} />
            {/* CR-019 / CR-022: plan revenue is monthly and in AED, kept apart from visit GMV */}
            <OverviewCard icon="shield" title="Care plans" rows={[['Active', stats.activePlans], ['Waiting for payment', stats.pendingPlans, stats.pendingPlans > 0],
              ['Payment due', stats.paymentDuePlans, stats.paymentDuePlans > 0], ['Plan revenue / month', money(stats.planRevenuePerMonth)]]} />
            <OverviewCard icon="sos" tone="sos" title="Safety" rows={[['Active SOS', stats.activeSos, stats.activeSos > 0]]} />
            {/* CR-038: numbers the upgrade could not put into international form — ask the person for a correct one */}
            <section className="card" aria-label="Phone numbers to fix">
              <div className="card-head"><IconTile name="phone" tone={phonesToFix.length ? 'sos' : 'ok'} /><h3>Phone numbers to fix</h3></div>
              {phonesToFix.length === 0 ? <p className="muted" style={{ margin: 0 }}>All numbers are in international form ✓</p> : (
                <ul className="fix-list">
                  {phonesToFix.map(x => <li key={`${x.userId}-${x.field}`}><b>{x.name}</b> <span className="muted">({x.role.toLowerCase()}) · {x.field}:</span> {x.value}</li>)}
                </ul>
              )}
            </section>
          </div>
        )}
      </section>}
    </>
  )
}

function OverviewCard({ icon, tone, title, rows, note }) {
  return (
    <section className="card" aria-label={title}>
      <div className="card-head"><IconTile name={icon} tone={tone} /><h3>{title}</h3></div>
      <dl className="stat-list">
        {rows.map(([label, value, hot]) => <div key={label} className={hot ? 'hot' : ''}><dt>{label}</dt><dd>{value}</dd></div>)}
      </dl>
      {note && <p className="muted small" style={{ margin: 0 }}>{note}</p>}
    </section>
  )
}
