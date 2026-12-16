import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, firstName, formatDate, greetingFor, parseUtc, phoneIn, todayInWords, whatsAppLink } from '../api'
import { useAuth } from '../auth'
import Icon, { CategoryTile, IconTile } from '../components/Icon'
import CheckInCard from '../components/CheckInCard'
import MedicineToday from '../components/MedicineToday'
import StatusBadge from '../components/StatusBadge'
import VisitTimeline from '../components/VisitTimeline'
import { useSos } from '../components/SosButton'
import { useCallMe } from '../components/SupportBox'
import { Avatar, Skeleton } from '../components/ui'
import Alert from '../components/Alert'

/** The next visit that hasn't finished (soonest first). */
function NextVisit() {
  const [visit, setVisit] = useState(undefined)
  const [error, setError] = useState('')
  useEffect(() => {
    api('/bookings/mine').then(list => {
      const upcoming = list.filter(b => ['Requested', 'Accepted', 'InProgress'].includes(b.status))
        .sort((a, b) => parseUtc(a.scheduledAt) - parseUtc(b.scheduledAt))
      setVisit(upcoming[0] ?? null)
    }).catch(e => { setError(e.message); setVisit(null) })
  }, [])
  if (visit === undefined) return <Skeleton height={200} />
  return (
    <section className="card wide" aria-labelledby="next-visit-title">
      <div className="card-head"><IconTile name="calendar" /><h2 id="next-visit-title">Your next visit</h2></div>
      <Alert>{error}</Alert>
      {!visit ? (
        <div className="stack">
          <p className="muted">No visits booked yet. Book a bath, a nurse, a companion or help at home whenever you need it.</p>
          <Link to="/book" className="btn btn-lg"><Icon name="plus" />Book a service</Link>
        </div>
      ) : (
        <div className="stack">
          <div className="visit-head">
            <CategoryTile category={visit.service.category} />
            <div style={{ flex: 1, minWidth: 0 }}>
              <h3>{visit.service.name}</h3>
              <p className="visit-when"><Icon name="clock" size={22} /> {formatDate(visit.scheduledAt, visit.country)}</p>
            </div>
            <StatusBadge status={visit.status} />
          </div>
          <VisitTimeline b={visit} />
          {visit.caregiverName
            ? <div className="person"><Avatar name={visit.caregiverName} /><div className="who"><b>{visit.caregiverName}</b><span className="muted">Your caregiver</span></div>
                {visit.caregiverPhone && <a className="btn btn-lg" href={`tel:${visit.caregiverPhone}`}><Icon name="phone" />Call</a>}</div>
            : <p className="muted">We are finding a verified caregiver for you. You'll see their name and phone here.</p>}
          <Link to="/bookings" className="btn btn-ghost btn-lg">See all my visits<Icon name="arrowRight" /></Link>
        </div>
      )}
    </section>
  )
}

/** CR-034: the elder's home — greeting, four big tiles, and today's check-in, medicines and next visit. */
export default function ElderHome() {
  const { user, config } = useAuth()
  const sos = useSos()
  const callMe = useCallMe()
  const familyPhone = phoneIn(user.emergencyContact)
  const whatsApp = config?.whatsApp?.[user.country]
  return (
    <>
      <div className="greeting">
        <div>
          <p className="date">{todayInWords(user.country)}</p>
          <h1>{greetingFor(user.country)}, {firstName(user.fullName)}</h1>
        </div>
      </div>

      <div className="hero-tiles">
        <button type="button" className="tile tile-help" onClick={sos.send}>
          <IconTile name="sos" /><span><b>Get help now</b><small>Alert our care team</small></span>
        </button>
        <Link to="/book" className="tile"><IconTile name="calendar" tone="Nursing" /><span><b>Book a service</b><small>Bath, nurse, companion…</small></span></Link>
        <Link to="/bookings" className="tile"><IconTile name="clock" tone="Bathing" /><span><b>My visits</b><small>Times and caregivers</small></span></Link>
        <button type="button" className="tile" onClick={callMe.open}><IconTile name="phone" tone="accent" /><span><b>Call us</b><small>We'll phone you back</small></span></button>
      </div>
      {(familyPhone || whatsApp) && (
        <div className="row" style={{ marginTop: 'var(--sp-3)' }}>
          {familyPhone && <a className="btn btn-lg btn-ghost" href={`tel:${familyPhone}`}><Icon name="family" />Call family</a>}
          {whatsApp && <a className="btn btn-lg btn-whatsapp" href={whatsAppLink(whatsApp)} target="_blank" rel="noopener noreferrer"><Icon name="chat" />Chat on WhatsApp</a>}
        </div>
      )}

      <h2>Today</h2>
      <div className="today">
        <CheckInCard />
        <section className="card" aria-labelledby="meds-title">
          <div className="card-head"><IconTile name="pill" tone="Physiotherapy" /><h2 id="meds-title">Medicines</h2></div>
          <MedicineToday base="/medicines" mode="elder" />
          <Link to="/safety" className="btn btn-quiet">Change my medicines<Icon name="arrowRight" /></Link>
        </section>
        <NextVisit />
      </div>
      {sos.dialog}
      {callMe.dialog}
    </>
  )
}
