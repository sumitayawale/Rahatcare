import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, money } from '../../api'
import { useAuth, homeFor } from '../../auth'
import Icon, { IconTile } from '../../components/Icon'

// The approved plan text, used only if the plan list can't be loaded.
export const PLAN_FALLBACK = { id: 0, name: 'Parents in India — Care Plan', elderCountry: 'India', price: { amount: 499, currency: 'AED' },
  items: [{ serviceId: 1, serviceName: 'Nurse Home Visit (vitals & medicines)', visitsPerMonth: 4 }, { serviceId: 2, serviceName: 'Companion Walk & Chat', visitsPerMonth: 8 }] }

export const CATEGORY_TEXT = {
  Bathing: 'Safe, gentle help with bathing.',
  Nursing: 'Nurse visits for health checks, medicines and wound care.',
  HelpingHand: 'Company, walks, meals, errands and escorts.',
  Physiotherapy: 'Gentle exercises at home to keep moving.',
}

/** Live services and plans (public endpoints). `services` is null while loading and 'error' if it failed. */
export function useCatalogue() {
  const [services, setServices] = useState(null)
  const [plans, setPlans] = useState(null)
  const [tick, setTick] = useState(0)
  useEffect(() => {
    let live = true
    setServices(null)
    api('/services').then(s => live && setServices(s)).catch(() => live && setServices('error'))
    api('/plans').then(p => live && setPlans(p)).catch(() => live && setPlans([]))
    return () => { live = false }
  }, [tick])
  const plan = plans ? (plans.find(p => p.elderCountry === 'India') ?? PLAN_FALLBACK) : null
  return { services, plan, retry: () => setTick(t => t + 1) }
}

export const planLines = plan => plan.items.map(i => {
  const [name, hint] = i.serviceName.split(' (')
  return { id: i.serviceId, count: i.visitsPerMonth, name, hint: hint ? hint.replace(/\)$/, '') : '' }
})

/** "Get started" — or "Open my home" for someone who is already logged in. */
export function GetStarted({ className = 'btn pub-btn pub-btn-hero', children = 'Get started', to = '/register' }) {
  const { user } = useAuth()
  return user
    ? <Link to={homeFor(user.role)} className={className}>Open my home<Icon name="arrowRight" /></Link>
    : <Link to={to} className={className}>{children}<Icon name="arrowRight" /></Link>
}

export function SectionHead({ id, kicker, title, children, center = false, onDark = false }) {
  return (
    <header className={`pub-sechead${center ? ' is-center' : ''}${onDark ? ' on-dark' : ''}`}>
      {kicker && <p className="pub-eyebrow">{kicker}</p>}
      <h2 id={id}>{title}</h2>
      <span className="pub-rule" aria-hidden="true" />
      {children && <p className="pub-lead">{children}</p>}
    </header>
  )
}

export function Steps({ items }) {
  return (
    <ol className="pub-steps">
      {items.map(([title, text]) => <li key={title}><b>{title}</b><span>{text}</span></li>)}
    </ol>
  )
}

/** The plan, as a calm card (families page) — price, what is included, how it is paid. */
export function PlanCard({ plan }) {
  if (!plan) return <div id="plan" className="pub-plan pub-plan-loading skeleton" aria-busy="true" style={{ minHeight: 320 }} />
  return (
    <div className="pub-plan" id="plan">
      <p className="pub-eyebrow">The care plan</p>
      <h3>{plan.name}</h3>
      <p className="pub-plan-price"><b>{money(plan.price)}</b><span> a month, for each parent</span></p>
      <ul className="pub-ticks">
        {planLines(plan).map(l => <li key={l.id}><Icon name="check" /><span><b>{l.count}</b> × {l.name} every month{l.hint && <span className="pub-hint"> ({l.hint})</span>}</span></li>)}
        <li><Icon name="check" /><span>One-tap SOS for your parent</span></li>
        <li><Icon name="check" /><span>A monthly summary of every visit</span></li>
        <li><Icon name="check" /><span>Payment is arranged with our team — no card needed</span></li>
      </ul>
      <p className="pub-hint">Extra visits are charged at normal prices.</p>
    </div>
  )
}

export function JoinBand() {
  return (
    <section aria-labelledby="join-title" className="pub-wrap">
      <div className="pub-join" data-reveal>
        <IconTile name="hands" tone="gold" />
        <div>
          <h2 id="join-title">Care professional? Join us.</h2>
          <p>Nurses, helpers and physiotherapists: choose the visits that suit you. Our team checks every caregiver first.</p>
        </div>
        <Link to="/register?role=Caregiver" className="btn btn-ghost pub-btn pub-btn-lg">Join as a caregiver<Icon name="arrowRight" /></Link>
      </div>
    </section>
  )
}

export const fromPrice = (services, category, currency) => {
  if (!Array.isArray(services)) return null
  const prices = services.filter(s => s.category === category).map(s => s.prices.find(p => p.currency === currency)?.amount).filter(x => x != null)
  return prices.length ? money({ amount: Math.min(...prices), currency }) : null
}

export const durationText = m => (m < 90 ? `${m} min` : m % 60 === 0 ? `${m / 60} hours` : `${Math.round(m / 6) / 10} hours`)
