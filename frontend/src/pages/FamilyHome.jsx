import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, firstName, formatDate, money, paidUntil, parseUtc } from '../api'
import Alert from '../components/Alert'
import SosButton from '../components/SosButton'
import FamilyCheckIn from '../components/FamilyCheckIn'
import FamilyMedicines from '../components/FamilyMedicines'
import SupportBox from '../components/SupportBox'
import Icon, { IconTile } from '../components/Icon'
import { useConfirm } from '../components/Dialog'
import { Avatar, Chip, EmptyState, Loading } from '../components/ui'
import { useAuth } from '../auth'

/** CR-019: the care plan on offer, in plain words. */
function PlanCard({ plan }) {
  return (
    <section className="card plan" aria-labelledby={`plan-${plan.id}`}>
      <div className="card-head"><IconTile name="shield" /><h2 id={`plan-${plan.id}`}>{plan.name}</h2></div>
      <p className="plan-price"><b>{money(plan.price)}</b> per month, per parent</p>
      <p>{plan.description}</p>
      <ul>
        {plan.items.map(i => <li key={i.serviceId}><b>{i.visitsPerMonth}</b> × {i.serviceName} every month</li>)}
        <li>One-tap <b>SOS</b> and a <b>monthly visit summary</b></li>
      </ul>
      <p className="muted">Payment is arranged with our team — no card needed here. The plan starts once payment is received.</p>
    </section>
  )
}

/** Traffic-light chips for one parent: check-in, medicines, next visit, care plan (words + icons, not colour alone). */
function Glance({ elder, plan, checkIn, adherence, nextVisit }) {
  const name = firstName(elder.fullName)
  const checkChip = !checkIn ? <Chip icon="clock">Checking…</Chip>
    : !checkIn.enabled ? <Chip icon="info">“I'm OK” is off</Chip>
    : checkIn.doneToday ? <Chip tone="ok" icon="checkCircle">Said “I'm OK” today</Chip>
    : checkIn.missed || checkIn.openMissedDays?.length ? <Chip tone="danger" icon="alert">Missed — please call {name}</Chip>
    : checkIn.teamActionToday === 'CalledAllFine' ? <Chip tone="ok" icon="checkCircle">Our team called — all fine</Chip>
    : <Chip tone="warn" icon="clock">Not yet (by {checkIn.deadline} {checkIn.zone})</Chip>
  const medChip = !adherence ? <Chip icon="clock">Checking…</Chip>
    : adherence.todayDue === 0 && adherence.weekDue === 0 ? <Chip icon="pill">None due yet</Chip>
    : <Chip tone={adherence.todayTaken < adherence.todayDue ? 'warn' : 'ok'} icon="pill">{adherence.todayTaken} of {adherence.todayDue} today</Chip>
  const paymentDue = plan?.status === 'Active' && plan.currentPeriodEnd && parseUtc(plan.currentPeriodEnd) <= new Date()
  const planChip = !plan ? <Chip icon="shield">No care plan</Chip>
    : plan.status === 'Pending' ? <Chip tone="warn" icon="clock">Requested — we'll call you</Chip>
    : paymentDue ? <Chip tone="danger" icon="alert">Payment due</Chip>
    : <Chip tone="ok" icon="shield">Active · paid until {paidUntil(plan.currentPeriodEnd, elder.country)}</Chip>
  return (
    <div className="glance">
      <div className="glance-item"><span className="label">Daily “I'm OK”</span>{checkChip}</div>
      <div className="glance-item"><span className="label">Medicines</span>{medChip}</div>
      <div className="glance-item"><span className="label">Next visit</span>
        {nextVisit ? <span><b>{nextVisit.service.name}</b><br /><span className="small">{formatDate(nextVisit.scheduledAt, nextVisit.country)}</span></span>
          : <Chip icon="calendar">None booked</Chip>}</div>
      <div className="glance-item"><span className="label">Care plan</span>{planChip}</div>
    </div>
  )
}

function ParentCard({ summary, offer, nextVisit, onRequestPlan }) {
  const { elder, plan, allowance } = summary
  const [checkIn, setCheckIn] = useState(null)
  const [adherence, setAdherence] = useState(null)
  const refresh = useCallback(() => {
    api(`/family/elders/${elder.id}/checkin`).then(setCheckIn).catch(() => {})
    api(`/family/elders/${elder.id}/medicines/adherence`).then(setAdherence).catch(() => {})
  }, [elder.id])
  useEffect(() => { refresh() }, [refresh])
  return (
    <section className="card parent-card" aria-labelledby={`elder-${elder.id}`}>
      <div className="parent-head">
        <Avatar name={elder.fullName} size="lg" />
        <div style={{ flex: 1, minWidth: 0 }}>
          <h2 id={`elder-${elder.id}`}>{elder.fullName}</h2>
          <span className="muted"><Icon name="location" size={20} /> {elder.city}, {elder.country}</span>
        </div>
      </div>
      <Glance elder={elder} plan={plan} checkIn={checkIn} adherence={adherence} nextVisit={nextVisit} />
      {plan?.status === 'Active' && allowance.length > 0 && (
        <p className="small" style={{ margin: 0 }}>Plan visits this month: {allowance.map(a => `${a.serviceName.split(' (')[0]} ${a.used} of ${a.included}`).join(' · ')}</p>
      )}
      <div className="actions-grid">
        <Link to={`/family/elders/${elder.id}/book`} className="btn btn-lg"><Icon name="calendar" />Book a visit</Link>
        <Link to={`/family/elders/${elder.id}/summary`} className="btn btn-lg btn-ghost"><Icon name="document" />Monthly summary</Link>
        <Link to={`/family/elders/${elder.id}/safety`} className="btn btn-lg btn-ghost"><Icon name="heart" />Health card &amp; safety</Link>
        <SosButton elder={elder} className="btn btn-lg btn-sos" />
      </div>
      <details className="more">
        <summary><Icon name="arrowRight" size={22} />Today: “I'm OK” and medicines</summary>
        <div className="stack" style={{ marginTop: 'var(--sp-3)' }}>
          <FamilyCheckIn elder={elder} onChange={refresh} />
          <FamilyMedicines elder={elder} onChange={refresh} />
        </div>
      </details>
      <div className="row">
        <SupportBox country={elder.country} elder={elder} showWhatsApp={false} />
        <Link to={`/family/elders/${elder.id}/edit`} className="btn btn-lg btn-quiet"><Icon name="edit" />Edit details</Link>
      </div>
      {!plan && offer && (
        <button className="btn btn-lg btn-ghost" onClick={() => onRequestPlan(elder, offer)}>
          <Icon name="shield" />Request the {offer.name} — our team will contact you for payment
        </button>
      )}
    </section>
  )
}

/** CR-019 / CR-034: "My parents" — an at-a-glance card per parent. */
export default function FamilyHome() {
  const { user } = useAuth()
  const confirm = useConfirm()
  const [summaries, setSummaries] = useState(null)
  const [plans, setPlans] = useState([])
  const [visits, setVisits] = useState([])
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const load = useCallback(async () => {
    try {
      const [elders, p, v] = await Promise.all([api('/family/elders'), api('/plans'), api('/bookings/mine')])
      setPlans(p); setVisits(v)
      setSummaries(await Promise.all(elders.map(e => api(`/family/elders/${e.id}/summary`))))
    } catch (e) { setError(e.message) }
  }, [])
  useEffect(() => { load() }, [load])

  const request = async (elder, plan) => {
    const yes = await confirm({ icon: 'shield', title: `Request the ${plan.name}?`,
      message: `${money(plan.price)} per month for ${elder.fullName}. Our team will contact you for payment; the plan starts once it is received.`,
      yes: 'Yes, request the plan', no: 'No, go back' })
    if (!yes) return
    setError(''); setNotice('')
    try {
      await api(`/family/elders/${elder.id}/plan`, { method: 'POST', body: { carePlanId: plan.id } })
      setNotice(`Thank you! We have your request for ${elder.fullName}. Our team will contact you for payment, then the plan starts.`)
      await load()
    } catch (e) { setError(e.message) }
  }
  const nextVisitOf = elderId => visits.filter(b => b.elderId === elderId && ['Requested', 'Accepted', 'InProgress'].includes(b.status))
    .sort((a, b) => parseUtc(a.scheduledAt) - parseUtc(b.scheduledAt))[0]

  return (
    <>
      <div className="page-head">
        <div>
          <p className="muted" style={{ margin: 0, fontWeight: 700 }}>Hello, {firstName(user.fullName)}</p>
          <h1>My parents</h1>
        </div>
        <Link to="/family/elders/new" className="btn btn-lg"><Icon name="plus" />Add a parent</Link>
      </div>
      <Alert>{error}</Alert>
      {notice && <Alert type="success" title="Request sent">{notice}</Alert>}
      {!summaries && !error && <Loading text="Loading your parents…" />}
      {summaries?.length === 0 && (
        <EmptyState icon="family" title="Add your mother or father"
          action={<Link to="/family/elders/new" className="btn btn-lg"><Icon name="plus" />Add a parent</Link>}>
          Then you can book visits for them, see their daily “I'm OK” and medicines, and get a monthly summary. They do not need a phone or an account.
        </EmptyState>
      )}
      <div className="list">
        {summaries?.map(s => (
          <ParentCard key={s.elder.id} summary={s} offer={plans.find(p => p.elderCountry === s.elder.country)}
            nextVisit={nextVisitOf(s.elder.id)} onRequestPlan={request} />
        ))}
      </div>
      <section className="card" style={{ marginTop: 'var(--sp-5)' }} aria-labelledby="help-title">
        <div className="card-head"><IconTile name="phone" tone="accent" /><h2 id="help-title">Talk to our team</h2></div>
        <p className="muted">We can book visits for you, answer questions about care, or help in an emergency.</p>
        <SupportBox country={user.country} />
      </section>
      {plans.map(p => <PlanCard key={p.id} plan={p} />)}
    </>
  )
}
