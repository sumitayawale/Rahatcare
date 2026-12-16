import { useEffect, useState } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { api, CATEGORY_LABEL, money } from '../api'
import { useAuth, homeFor } from '../auth'
import CareIllustration from '../components/Illustration'
import Icon, { CategoryTile, IconTile } from '../components/Icon'

// Only claims that are true of the product today: caregivers are verified by our team (CR-002), one-tap SOS (CR-019/027),
// daily "I'm OK" check-in and medicine reminders (CR-027/030), family updates incl. arrival photo (CR-031). No ratings or counts.
const TRUST = [
  ['shield', 'Verified caregivers', 'Our team checks every caregiver before they can take a visit.'],
  ['sos', 'One-tap SOS', 'One tap alerts our care team straight away.', 'sos'],
  ['checkCircle', "Daily “I'm OK” and medicine reminders", 'A gentle daily check-in, and each medicine shows on the home page when it is due.', 'ok'],
  ['family', 'Family is kept informed', 'See check-ins, medicines and visits — even from abroad.', 'accent'],
]
const CATEGORY_TEXT = {
  Bathing: 'Safe, gentle help with bathing.',
  Nursing: 'Nurse visits for health checks, medicines and wound care.',
  HelpingHand: 'Company, walks, meals, errands and escorts.',
  Physiotherapy: 'Gentle exercises at home to keep moving.',
}
// The approved catalogue text, used only if the plan list can't be loaded.
const PLAN_FALLBACK = { name: 'Parents in India — Care Plan', price: { amount: 499, currency: 'AED' },
  items: [{ serviceId: 'n', serviceName: 'Nurse Home Visit (vitals & medicines)', visitsPerMonth: 4 }, { serviceId: 'c', serviceName: 'Companion Walk & Chat', visitsPerMonth: 8 }] }

export default function Home() {
  const { user } = useAuth()
  const [services, setServices] = useState([])
  const [plans, setPlans] = useState(null)
  useEffect(() => {
    api('/services').then(setServices).catch(() => setServices([]))
    api('/plans').then(setPlans).catch(() => setPlans([]))
  }, [])
  if (user) return <Navigate to={homeFor(user.role)} replace />
  // "From" prices per category and currency, from the live catalogue.
  const from = (category, currency) => {
    const prices = services.filter(s => s.category === category).map(s => s.prices.find(p => p.currency === currency)?.amount).filter(x => x != null)
    return prices.length ? money({ amount: Math.min(...prices), currency }) : null
  }
  const plan = plans?.find(p => p.elderCountry === 'India') ?? (plans ? PLAN_FALLBACK : null)
  return (
    <>
      <section className="hero">
        <div>
          <span className="kicker"><Icon name="heart" size={22} />Care at home, with dignity</span>
          <h1>Caring hands for the people you love — at home.</h1>
          <p className="lead">Verified nurses, helpers and physiotherapists for bathing, nursing, meals and everyday help — in India and the UAE.</p>
          <div className="row">
            <Link to="/register" className="btn btn-xl">Get started<Icon name="arrowRight" /></Link>
            <Link to="/login" className="btn btn-xl btn-ghost">Log in</Link>
          </div>
          <p className="hero-links">
            <Link to="/register?role=Family">Arranging care for a parent?</Link><span aria-hidden="true"> · </span><Link to="/register?role=Caregiver">Join as a caregiver</Link>
          </p>
        </div>
        <CareIllustration />
      </section>

      <section aria-labelledby="how-title" className="section">
        <h2 id="how-title" className="section-title">How it works</h2>
        <ol className="how-steps">
          <li className="card"><b>Tell us what you need</b><span className="muted">Choose a service and a time in a few big, simple steps. Or ask us to call you.</span></li>
          <li className="card"><b>A verified caregiver accepts</b><span className="muted">You see their name and phone number before the visit.</span></li>
          <li className="card"><b>Care at home, and your family is kept informed</b><span className="muted">Your family sees when the caregiver arrives and when the visit is done.</span></li>
        </ol>
      </section>

      <section aria-labelledby="services-title" className="section">
        <h2 id="services-title" className="section-title">Our services</h2>
        <div className="service-tiles">
          {Object.keys(CATEGORY_LABEL).map(c => (
            <div key={c} className="card service-tile">
              <CategoryTile category={c} />
              <b>{CATEGORY_LABEL[c]}</b>
              <span className="muted">{CATEGORY_TEXT[c]}</span>
              {(from(c, 'INR') || from(c, 'AED')) && <span className="from">From {[from(c, 'INR'), from(c, 'AED')].filter(Boolean).join(' · ')}</span>}
            </div>
          ))}
        </div>
      </section>

      {plan && (
        <section aria-labelledby="abroad-title" className="section abroad">
          <div className="abroad-text">
            <span className="kicker kicker-on-dark"><Icon name="family" size={22} />For families abroad</span>
            <h2 id="abroad-title">{plan.name}</h2>
            <p className="abroad-price"><b>{money(plan.price)}</b> a month, for each parent</p>
            <ul className="ticks">
              {plan.items.map(i => <li key={i.serviceId}><Icon name="check" />{i.visitsPerMonth} × {i.serviceName} every month</li>)}
              <li><Icon name="check" />One-tap SOS for your parent</li>
              <li><Icon name="check" />A monthly summary of every visit</li>
              <li><Icon name="check" />Payment is arranged with our team — no card needed</li>
            </ul>
            <Link to="/register?role=Family" className="btn btn-xl btn-gold">See the plan<Icon name="arrowRight" /></Link>
          </div>
        </section>
      )}

      <section aria-labelledby="trust-title" className="section">
        <h2 id="trust-title" className="section-title">Why families trust RahatCare</h2>
        <div className="value-props">
          {TRUST.map(([icon, title, text, tone]) => (
            <div key={title} className="card value"><IconTile name={icon} tone={tone} /><div><b>{title}</b><span className="muted">{text}</span></div></div>
          ))}
        </div>
      </section>

      <section aria-labelledby="join-title" className="section join">
        <IconTile name="hands" tone="gold" />
        <div>
          <h2 id="join-title">Care professional? Join us</h2>
          <p>Nurses, helpers and physiotherapists: choose the visits that suit you. Our team checks every caregiver first.</p>
        </div>
        <Link to="/register?role=Caregiver" className="btn btn-xl btn-ghost">Join as a caregiver<Icon name="arrowRight" /></Link>
      </section>
    </>
  )
}
