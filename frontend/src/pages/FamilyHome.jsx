import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, money, paidUntil } from '../api'
import Alert from '../components/Alert'
import SosButton from '../components/SosButton'
import FamilyCheckIn from '../components/FamilyCheckIn'
import FamilyMedicines from '../components/FamilyMedicines'
import SupportBox from '../components/SupportBox'
import { useAuth } from '../auth'

const PLAN_STATUS = { Active: '✅ Plan active', Pending: '⏳ Plan requested — our team will contact you for payment' }

/** CR-019: the care plan on offer, in plain words. */
function PlanCard({ plan }) {
  return (
    <div className="card plan">
      <h2>{plan.name}</h2>
      <p className="plan-price"><b>{money(plan.price)}</b> per month, per parent</p>
      <p>{plan.description}</p>
      <ul>
        {plan.items.map(i => <li key={i.serviceId}><b>{i.visitsPerMonth}</b> × {i.serviceName} every month</li>)}
        <li>One-tap <b>SOS</b> and a <b>monthly visit summary</b></li>
      </ul>
      <p className="muted">Payment is arranged with our team — no card needed here. The plan starts once payment is received.</p>
    </div>
  )
}

/** CR-019: "My parents" — the family member's home page. */
export default function FamilyHome() {
  const { user } = useAuth()
  const [summaries, setSummaries] = useState(null)
  const [plans, setPlans] = useState([])
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')

  const load = useCallback(async () => {
    try {
      const [elders, p] = await Promise.all([api('/family/elders'), api('/plans')])
      setPlans(p)
      setSummaries(await Promise.all(elders.map(e => api(`/family/elders/${e.id}/summary`))))
    } catch (e) { setError(e.message) }
  }, [])
  useEffect(() => { load() }, [load])

  const request = async (elder, plan) => {
    if (!window.confirm(`Request the “${plan.name}” (${money(plan.price)} per month) for ${elder.fullName}? Our team will contact you for payment.`)) return
    setError(''); setNotice('')
    try {
      await api(`/family/elders/${elder.id}/plan`, { method: 'POST', body: { carePlanId: plan.id } })
      setNotice(`Thank you! We have your request for ${elder.fullName}. Our team will contact you for payment, then the plan starts.`)
      await load()
    } catch (e) { setError(e.message) }
  }

  return (
    <>
      <div className="page-head">
        <h1>My parents</h1>
        <Link to="/family/elders/new" className="btn btn-lg">＋ Add a parent</Link>
      </div>
      <Alert>{error}</Alert>
      {notice && <Alert type="success">{notice}</Alert>}
      {/* CR-028: the team phones the family member back */}
      <SupportBox country={user.country} />
      {summaries?.length === 0 && (
        <div className="card empty">
          Add your mother or father to book visits for them. They don't need a phone app or an account.
          <div className="row"><Link to="/family/elders/new" className="btn btn-lg">Add a parent</Link></div>
        </div>
      )}
      <div className="list">
        {summaries?.map(({ elder, plan, allowance }) => {
          const offer = plans.find(p => p.elderCountry === elder.country)
          return (
            <section key={elder.id} className="card elder-card" aria-labelledby={`elder-${elder.id}`}>
              <div className="booking-head">
                <h2 id={`elder-${elder.id}`}>{elder.fullName}</h2>
                <span className="muted">📍 {elder.city}, {elder.country}</span>
              </div>
              {plan
                ? <p><b>{PLAN_STATUS[plan.status]}</b>{plan.status === 'Active' &&
                    ` · ${plan.planName} · paid until ${paidUntil(plan.currentPeriodEnd, elder.country)}`}</p>
                : <p className="muted">No care plan — visits are paid one by one ({elder.currency}).</p>}
              {plan?.status === 'Active' && allowance.length > 0 && (
                <p>This month: {allowance.map(a => `${a.serviceName.split(' (')[0]} ${a.used} of ${a.included}`).join(' · ')}</p>
              )}
              <div className="row">
                <Link to={`/family/elders/${elder.id}/book`} className="btn btn-lg">Book a visit</Link>
                <Link to={`/family/elders/${elder.id}/summary`} className="btn btn-lg btn-ghost">Monthly summary</Link>
                <Link to={`/family/elders/${elder.id}/edit`} className="btn btn-lg btn-ghost">Edit details</Link>
                <Link to={`/family/elders/${elder.id}/safety`} className="btn btn-lg btn-ghost">Medical ID &amp; check-in</Link>
              </div>
              <FamilyCheckIn elder={elder} />
              <FamilyMedicines elder={elder} />
              {!plan && offer && (
                <button className="btn btn-lg btn-ghost" onClick={() => request(elder, offer)}>
                  Request the {offer.name} — our team will contact you for payment
                </button>
              )}
              <SupportBox country={elder.country} elder={elder} showWhatsApp={false} />
              <SosButton elder={elder} />
            </section>
          )
        })}
      </div>
      {plans.map(p => <PlanCard key={p.id} plan={p} />)}
    </>
  )
}
