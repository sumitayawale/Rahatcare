import { useEffect, useState } from 'react'
import { Dialog } from '../components/Dialog'
import { Link } from 'react-router-dom'
import { api, firstName, formatDate, greetingFor, parseUtc, todayInWords, whatsAppLink } from '../api'
import { formatPhone } from '../phone'
import { RELATION_WORD } from '../components/EmergencyContactFields'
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
          <p className="muted">You have no visits booked. When you need a bath, a nurse or a helping hand, book a visit here.</p>
          <Link to="/book" className="btn btn-lg"><Icon name="plus" />Book a visit</Link>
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
            : <p className="muted">We are finding a caregiver for you. You will see their name and phone number here.</p>}
          <Link to="/bookings" className="btn btn-ghost btn-lg">See all my visits<Icon name="arrowRight" /></Link>
        </div>
      )}
    </section>
  )
}

/** "Talk to us": ask our team to call back, WhatsApp (when set up for the country), or call my family (when we have their number). */
function TalkToUs({ onClose, onCallMe, contact, whatsApp }) {
  return (
    <Dialog title="Talk to us" icon="chat" tone="accent" onClose={onClose}
      actions={[<button key="close" className="btn btn-xl btn-ghost" onClick={onClose}>Close</button>]}>
      <p>How would you like to talk?</p>
      <div className="stack" style={{ gap: 'var(--sp-3)' }}>
        <button type="button" className="choice-card" data-autofocus onClick={onCallMe}>
          <Icon name="phone" size={32} /><span><b>Please call me</b><span className="hint">Our team will phone you</span></span>
        </button>
        {whatsApp && <a className="choice-card" href={whatsAppLink(whatsApp)} target="_blank" rel="noopener noreferrer">
          <Icon name="chat" size={32} /><span><b>Chat on WhatsApp</b><span className="hint">Opens WhatsApp</span></span></a>}
        {contact?.phone && <a className="choice-card" href={`tel:${contact.phone}`}>
          <Icon name="family" size={32} /><span><b>Call {contact.name}</b>
            <span className="hint">{RELATION_WORD[contact.relation] ? `Your ${RELATION_WORD[contact.relation]} · ` : ''}{formatPhone(contact.phone)}</span></span></a>}
      </div>
    </Dialog>
  )
}

/** CR-034: the elder's home — greeting, a big "Help me now" bar, four tiles, then today's check-in, medicines and next visit. */
export default function ElderHome() {
  const { user, config } = useAuth()
  const sos = useSos()
  const callMe = useCallMe()
  const [talk, setTalk] = useState(false)
  // CR-038: the structured emergency contact (E.164), not a number guessed from free text
  const contact = user.emergencyContactDetails
  const whatsApp = config?.whatsApp?.[user.country]
  return (
    <>
      <div className="greeting">
        <span className="date-chip"><Icon name="calendar" size={20} />{todayInWords(user.country)}</span>
        <h1>{greetingFor(user.country)}, {firstName(user.fullName)}</h1>
        <p className="lead-soft">What would you like to do today?</p>
      </div>

      <button type="button" className="help-bar" onClick={sos.send}>
        <span className="help-bar-icon"><Icon name="sos" /></span>
        <span><b>Help me now</b><small>Tap if you need urgent help</small></span>
        <Icon name="arrowRight" className="help-bar-go" />
      </button>

      <div className="hero-tiles">
        <Link to="/book" className="tile tile-primary"><IconTile name="calendar" /><span><b>Book a visit</b><small>A bath, a nurse or a helping hand</small></span></Link>
        <Link to="/bookings" className="tile"><IconTile name="clock" tone="Bathing" /><span><b>My visits</b><small>When, and who is coming</small></span></Link>
        <Link to="/safety" className="tile"><IconTile name="heart" tone="sos" /><span><b>My health</b><small>Medicines and health card</small></span></Link>
        <button type="button" className="tile" onClick={() => setTalk(true)}><IconTile name="chat" tone="accent" /><span><b>Talk to us</b><small>Call, chat or call family</small></span></button>
      </div>

      <h2>Today</h2>
      <div className="today">
        <CheckInCard />
        <section className="card" aria-labelledby="meds-title">
          <div className="card-head"><IconTile name="pill" tone="Physiotherapy" /><h2 id="meds-title">Your medicines</h2></div>
          <MedicineToday base="/medicines" mode="elder" />
          <Link to="/safety" className="btn btn-quiet">Change my medicines<Icon name="arrowRight" /></Link>
        </section>
        <NextVisit />
      </div>
      {talk && <TalkToUs onClose={() => setTalk(false)} onCallMe={() => { setTalk(false); callMe.open() }} contact={contact} whatsApp={whatsApp} />}
      {sos.dialog}
      {callMe.dialog}
    </>
  )
}
