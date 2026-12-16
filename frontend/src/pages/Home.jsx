import { useEffect, useState } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { api, CATEGORY_LABEL, money } from '../api'
import { useAuth, homeFor } from '../auth'
import CareIllustration from '../components/Illustration'
import Icon, { CategoryTile, IconTile } from '../components/Icon'

// Only claims that are true of the product today: caregivers are verified by our team (CR-002), SOS (CR-019/027),
// family updates (check-in, medicines, arrival — CR-027/030/031), India & UAE (CR-018).
const VALUES = [
  ['shield', 'Verified caregivers', 'Every caregiver is checked by our team before they can take a visit.'],
  ['sos', 'One-tap SOS', 'Ask for help any time; our care team is alerted straight away.', 'sos'],
  ['family', 'Family stays in the loop', 'Daily check-in, medicines and visit updates — even from abroad.', 'accent'],
  ['location', 'India & UAE', 'Prices in ₹ in India and AED in the UAE.', 'Bathing'],
]
const CATEGORY_TEXT = {
  Bathing: 'Safe, dignified bathing and hygiene.',
  Nursing: 'Nurses for check-ups, medicines and wound care.',
  HelpingHand: 'Company, errands, meals and escorts.',
  Physiotherapy: 'Gentle exercises at home to keep moving.',
}

export default function Home() {
  const { user } = useAuth()
  const [services, setServices] = useState([])
  useEffect(() => { api('/services').then(setServices).catch(() => setServices([])) }, [])
  if (user) return <Navigate to={homeFor(user.role)} replace />
  // "From" prices per category and currency, from the live catalogue.
  const from = (category, currency) => {
    const prices = services.filter(s => s.category === category).map(s => s.prices.find(p => p.currency === currency)?.amount).filter(x => x != null)
    return prices.length ? money({ amount: Math.min(...prices), currency }) : null
  }
  return (
    <>
      <section className="hero">
        <div>
          <span className="kicker"><Icon name="heart" size={22} />Care at home, with dignity</span>
          <h1>Trusted help at home for the people you love</h1>
          <p className="lead">Book a verified caregiver for bathing, nursing, physiotherapy or a helping hand — in India and the UAE.</p>
          <div className="row">
            <Link to="/register" className="btn btn-xl">Get started<Icon name="arrowRight" /></Link>
            <Link to="/login" className="btn btn-xl btn-ghost">Log in</Link>
          </div>
          <p className="small" style={{ marginTop: 'var(--sp-3)' }}>
            <Link to="/register?role=Family">Arranging care for a parent?</Link> · <Link to="/register?role=Caregiver">Join as a caregiver</Link>
          </p>
        </div>
        <CareIllustration />
      </section>

      <section aria-labelledby="why-title">
        <h2 id="why-title" className="sr-only">Why RahatCare</h2>
        <div className="value-props">
          {VALUES.map(([icon, title, text, tone]) => (
            <div key={title} className="card value"><IconTile name={icon} tone={tone} /><div><b>{title}</b><span className="muted">{text}</span></div></div>
          ))}
        </div>
      </section>

      <section aria-labelledby="how-title">
        <h2 id="how-title">How it works</h2>
        <ol className="how-steps">
          <li className="card"><b>Choose a service and a time</b><span className="muted">Big, simple steps — or ask us to call you and we'll book it.</span></li>
          <li className="card"><b>A verified caregiver accepts</b><span className="muted">You see their name and phone number before the visit.</span></li>
          <li className="card"><b>Care at home, then rate it</b><span className="muted">Your family sees when the caregiver arrives and when the visit is done.</span></li>
        </ol>
      </section>

      <section aria-labelledby="services-title">
        <h2 id="services-title">Our services</h2>
        <div className="grid2">
          {Object.keys(CATEGORY_LABEL).map(c => (
            <div key={c} className="card value">
              <CategoryTile category={c} />
              <div><b>{CATEGORY_LABEL[c]}</b><span className="muted">{CATEGORY_TEXT[c]}</span>
                {(from(c, 'INR') || from(c, 'AED')) && <span className="small" style={{ display: 'block', fontWeight: 750, marginTop: 4 }}>
                  From {[from(c, 'INR'), from(c, 'AED')].filter(Boolean).join(' · ')}</span>}</div>
            </div>
          ))}
        </div>
      </section>
    </>
  )
}
