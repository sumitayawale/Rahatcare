import { useCallback, useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, formatDate, money, parseUtc } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import Icon, { CategoryTile, IconTile } from '../components/Icon'
import StatusBadge from '../components/StatusBadge'
import { Chip, EmptyState, Skeleton, StarsRead, useSingleFlight } from '../components/ui'
import { JobCard, JobChips, Pay, shareOf, toDate, When } from './caregiver/JobParts'

const TIME_ZONE = { India: 'Asia/Kolkata', UAE: 'Asia/Dubai' }
const monthKey = (iso, country) => parseUtc(iso).toLocaleDateString('en-CA', { timeZone: TIME_ZONE[country] ?? 'UTC' }).slice(0, 7)

/** CR-002: unverified caregivers see where they are in the process instead of empty lists. */
function VerificationBanner() {
  const steps = [['Signed up', 'done'], ['Profile checked', 'current'], ['Ready for jobs', 'later']]
  return (
    <section className="card verify-card" aria-labelledby="verify-title">
      <div className="card-head"><IconTile name="badge" tone="accent" /><h2 id="verify-title">Our team is checking your profile</h2></div>
      <p>You'll be able to take jobs once it's approved. We may call you to talk about your experience.</p>
      <ol className="timeline timeline-3" aria-label="Your progress">
        {steps.map(([label, state], i) => (
          <li key={label} className={state === 'later' ? '' : state} aria-current={state === 'current' ? 'step' : undefined}>
            <span className="dot"><Icon name={state === 'done' ? 'check' : ['user', 'badge', 'hands'][i]} /></span>
            <span>{label}<span className="sr-only">{state === 'done' ? ' — done' : state === 'current' ? ' — in progress' : ' — later'}</span></span>
          </li>
        ))}
      </ol>
    </section>
  )
}

/** Open request: reduced details only (service, time, "Locality, City"). Name, address and phone come after accepting. */
/** CR-024: open jobs carry no country; caregivers only ever see jobs in their own country (CR-018), so use theirs. */
function OpenJobCard({ j, country, percent, onAccept }) {
  return (
    <article className="card job" aria-labelledby={`open-${j.id}`}>
      <div className="visit-head">
        <CategoryTile category={j.service.category} />
        <div className="grow">
          <h3 id={`open-${j.id}`}>{j.service.name}</h3>
          <When iso={j.scheduledAt} country={country} />
        </div>
        <StatusBadge status={j.status} />
      </div>
      <Pay price={j.price} percent={percent} />
      <JobChips askedBy={j.askedForYouBy} />
      <p className="job-line"><Icon name="location" size={22} /><span>{j.area || 'Area shared after you accept'} · {j.service.durationMinutes} min</span></p>
      <p className="muted small" style={{ margin: 0 }}>You'll see the elder's name, full address and phone number after you accept.</p>
      <button className="btn btn-xl btn-block" onClick={() => onAccept(j)}><Icon name="check" />Accept job<span className="sr-only">: {j.service.name}</span></button>
    </article>
  )
}

/**
 * CR-035: the caregiver's app, phone-first. Three sections (bottom bar): Today (/caregiver), Open jobs (/caregiver/open)
 * and Earnings (/caregiver/earnings, with the visit history). Same API calls and rules as before.
 */
export default function CaregiverDashboard({ section = 'today' }) {
  const { user } = useAuth()
  const [verified, setVerified] = useState(user.isVerified)
  const [open, setOpen] = useState(null)
  const [mine, setMine] = useState(null)
  const [earnings, setEarnings] = useState(null) // CR-019 review: the caregiver's share, worked out by the server
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [filter, setFilter] = useState('All')
  const [now, setNow] = useState(() => Date.now())
  const once = useSingleFlight()

  const load = useCallback(async () => {
    try {
      const [me, m, e] = await Promise.all([api('/auth/me'), api('/bookings/mine'), api('/bookings/earnings')])
      setVerified(me.isVerified); setMine(m); setEarnings(e)
      // CR-002: open jobs are only for verified caregivers.
      setOpen(me.isVerified ? await api('/bookings/open') : [])
    } catch (e) { setError(e.message) }
  }, [])
  useEffect(() => { load() }, [load])
  useEffect(() => { const t = setInterval(() => setNow(Date.now()), 30000); return () => clearInterval(t) }, [])

  // Per job and action (e.g. "start-12"): a double tap sends one request; other jobs, and Refresh, are never blocked.
  const act = (id, action, success) => action ? once(`${action}-${id}`, async () => {
    setError(''); setNotice('')
    try { await api(`/bookings/${id}/${action}`, { method: 'POST' }); if (success) setNotice(success) }
    catch (e) { setError(e.message) } // CR-003: e.g. "Another caregiver has already accepted this job"
    await load() // always refresh so the screen matches what really happened
  }) : load()
  const accept = j => act(j.id, 'accept', `Job accepted: ${j.service.name}, ${formatDate(j.scheduledAt, user.country)}. It's on your Today list.`)

  const percent = earnings?.sharePercent
  const sorted = useMemo(() => [...(mine ?? [])].sort((a, b) => toDate(a.scheduledAt) - toDate(b.scheduledAt)), [mine])
  const active = sorted.filter(b => ['Accepted', 'InProgress'].includes(b.status))
  const hero = active.find(b => b.status === 'InProgress') ?? active[0]
  const rest = active.filter(b => b !== hero)
  const done = sorted.filter(b => b.status === 'Completed').reverse()
  const loading = mine === null

  const heading = { today: 'Today', open: 'Open jobs', earnings: 'Earnings' }[section]
  const head = (
    <div className="page-head">
      <div>
        <h1>{heading}</h1>
        {verified ? <Chip tone="ok" icon="badge">Verified caregiver</Chip> : <Chip tone="warn" icon="clock">Profile being checked</Chip>}
      </div>
      <button className="btn btn-ghost" onClick={() => act(null, null)}><Icon name="refresh" />Refresh</button>
    </div>
  )
  const messages = <>{notice && <Alert type="success" title="Done">{notice}</Alert>}<Alert>{error}</Alert></>

  if (section === 'open') {
    const shown = (open ?? []).filter(j => filter === 'All' || (filter === 'ForYou' && j.askedForYouBy))
    return (
      <>
        {head}{messages}
        {!verified && <VerificationBanner />}
        {verified && <>
          <div className="tabs" role="group" aria-label="Show jobs">
            {[['All', 'All jobs'], ['ForYou', 'Asked for you']].map(([v, label]) => (
              <button key={v} type="button" className="pill" aria-pressed={filter === v} onClick={() => setFilter(v)}>
                {v === 'ForYou' && <Icon name="starFilled" />}{label}{open && <span className="count">{v === 'All' ? open.length : open.filter(j => j.askedForYouBy).length}</span>}</button>
            ))}
          </div>
          {open === null && <><Skeleton height={260} /><Skeleton height={260} /></>}
          {open && shown.length === 0 && <EmptyState icon="hands" title={filter === 'ForYou' ? 'No one has asked for you yet' : 'No open jobs right now'}>
            {filter === 'ForYou' ? 'When an elder you have visited asks for you, the job shows here first.' : 'New jobs that match your skills appear here. Tap Refresh to check again.'}</EmptyState>}
          {shown.length > 0 && <h2 className="sr-only">Jobs you can accept</h2>}
          <div className="list">{shown.map(j => <OpenJobCard key={j.id} j={j} country={user.country} percent={percent} onAccept={accept} />)}</div>
        </>}
      </>
    )
  }

  if (section === 'earnings') {
    // CR-018: per currency, never added across currencies. "All time" is the server's figure; "this month" uses the
    // same rule (completed visits × share %) on the visits completed this calendar month in the caregiver's country.
    const allTime = (earnings?.earned ?? []).filter(m => m.amount > 0)
    const month = monthKey(new Date().toISOString(), user.country)
    const thisMonth = Object.values(done.filter(b => b.completedAt && monthKey(b.completedAt, user.country) === month)
      .reduce((acc, b) => { const c = b.price.currency; acc[c] = { amount: (acc[c]?.amount ?? 0) + b.price.amount, currency: c }; return acc }, {}))
      .map(t => shareOf(t, percent ?? 0))
    const monthName = new Date().toLocaleDateString(undefined, { month: 'long', timeZone: TIME_ZONE[user.country] ?? 'UTC' })
    return (
      <>
        {head}{messages}
        {loading ? <Skeleton height={180} /> : (
          <section className="card earn-card" aria-labelledby="earn-title">
            <div className="card-head"><IconTile name="money" tone="accent" /><h2 id="earn-title">Your earnings{percent != null && ` (${percent}% of each visit)`}</h2></div>
            <dl className="earn-grid">
              <div><dt>{monthName}</dt><dd>{thisMonth.length ? thisMonth.map(money).join(' · ') : money({ amount: 0, currency: user.currency })}</dd></div>
              <div><dt>All time</dt><dd>{allTime.length ? allTime.map(money).join(' · ') : money({ amount: 0, currency: user.currency })}</dd></div>
              <div><dt>Visits completed</dt><dd>{done.length}</dd></div>
            </dl>
            <p className="muted small" style={{ margin: 0 }}>Care plan visits count too. Amounts in different currencies are never added together.</p>
          </section>
        )}
        <h2>Visit history</h2>
        {!loading && done.length === 0 && <EmptyState icon="calendar" title="No completed visits yet">Visits you complete show here, with what you earned and the family's rating.</EmptyState>}
        <div className="list">
          {done.map(b => (
            <article key={b.id} className="card history-row" aria-labelledby={`h-${b.id}`}>
              <CategoryTile category={b.service.category} />
              <div className="history-main">
                <h3 id={`h-${b.id}`}>{b.service.name}</h3>
                <p className="muted" style={{ margin: 0 }}>{b.elderName} · {formatDate(b.completedAt ?? b.scheduledAt, b.country)}</p>
                {b.rating ? <p className="history-rating"><StarsRead rating={b.rating} />{b.review && <span>“{b.review}”</span>}</p>
                  : <p className="muted small" style={{ margin: 0 }}>Not rated yet</p>}
              </div>
              <p className="history-amount"><span className="sr-only">You earned </span>{percent != null ? money(shareOf(b.price, percent)) : money(b.price)}</p>
            </article>
          ))}
        </div>
      </>
    )
  }

  return (
    <>
      {head}{messages}
      {!verified && <VerificationBanner />}
      {loading && <><Skeleton height={320} /><Skeleton height={160} /></>}
      {!loading && hero && <><h2 className="sr-only">{hero.status === 'InProgress' ? 'Visit in progress' : 'Your next visit'}</h2>
        <JobCard b={hero} percent={percent} now={now} act={act} hero /></>}
      {!loading && rest.length > 0 && <>
        <h2>Coming up</h2>
        <div className="list">{rest.map(b => <JobCard key={b.id} b={b} percent={percent} now={now} act={act} />)}</div>
      </>}
      {!loading && !hero && verified && (
        <EmptyState icon="calendar" title="No visits booked for you yet"
          action={<Link to="/caregiver/open" className="btn btn-lg"><Icon name="hands" />See open jobs{open?.length ? ` (${open.length})` : ''}</Link>}>
          Accept an open job and it will show here, with the elder's name, address and phone number.
        </EmptyState>
      )}
    </>
  )
}
