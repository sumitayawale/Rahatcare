import { Link, Navigate } from 'react-router-dom'
import { CATEGORY_LABEL } from '../../api'
import { useAuth, homeFor } from '../../auth'
import Icon, { IconTile } from '../../components/Icon'
import { CategoryArt, FamilyAbroadScene, HeroScene } from './art'
import { CATEGORY_TEXT, GetStarted, JoinBand, SectionHead, Steps, fromPrice, planLines, useCatalogue } from './shared'
import { money } from '../../api'
import { useReveal, usePageMeta } from './usePublic'

// Only claims that are true of the product today (CR-002, CR-019, CR-027, CR-030, CR-031). No ratings, counts or testimonials.
const TRUST = [
  ['shield', 'Verified caregivers', 'Our team checks every one.'],
  ['sos', 'One-tap SOS', 'Our care team is alerted at once.', 'sos'],
  ['checkCircle', 'Daily “I’m OK”', 'A gentle check-in, and medicine reminders.', 'ok'],
  ['family', 'Family kept informed', 'Check-ins, medicines and visits.', 'accent'],
]

export default function Home() {
  const { user } = useAuth()
  const { services, plan } = useCatalogue()
  usePageMeta('RahatCare — Care at home, with dignity', 'Verified caregivers for bathing, nursing, physiotherapy and everyday help at home, in India and the UAE.')
  useReveal()
  if (user) return <Navigate to={homeFor(user.role)} replace />
  return (
    <>
      <section className="pub-hero" aria-labelledby="hero-title">
        <div className="pub-wrap pub-hero-grid">
          <div className="pub-hero-copy">
            <p className="pub-kicker"><Icon name="heart" size={18} />Care at home, with dignity</p>
            <h1 id="hero-title">Caring hands for the people you love — at home.</h1>
            <p className="pub-lead">Verified nurses, helpers and physiotherapists for bathing, nursing, meals and everyday help — in India and the UAE.</p>
            <div className="pub-cta-row">
              <GetStarted />
              <Link to="/services" className="btn btn-ghost pub-btn pub-btn-hero">See services</Link>
            </div>
            <p className="pub-hero-links">
              <Link to="/families">Arranging care for a parent?</Link><span aria-hidden="true">·</span><Link to="/register?role=Caregiver">Join as a caregiver</Link>
            </p>
          </div>
          <div className="pub-hero-art-wrap"><HeroScene /></div>
        </div>
      </section>

      <div className="pub-wrap">
        <ul className="pub-trust" aria-label="Why families trust RahatCare">
          {TRUST.map(([icon, title, text, tone]) => (
            <li key={title}><IconTile name={icon} tone={tone} /><div><b>{title}</b><span>{text}</span></div></li>
          ))}
        </ul>
      </div>

      <section className="pub-section" aria-labelledby="how-title">
        <div className="pub-wrap" data-reveal>
          <SectionHead id="how-title" kicker="How it works" title="Help at home in three easy steps" center />
          <Steps items={[
            ['Tell us what you need', 'Choose a service and a time in a few big, simple steps. Or ask us to call you.'],
            ['A verified caregiver accepts', 'You see their name and phone number before the visit.'],
            ['Care at home', 'Your family sees when the caregiver arrives and when the visit is done.'],
          ]} />
          <p className="pub-more"><Link to="/services#how-booking">More about booking<Icon name="arrowRight" size={20} /></Link></p>
        </div>
      </section>

      <section className="pub-section pub-band-soft" aria-labelledby="services-title">
        <div className="pub-wrap" data-reveal>
          <SectionHead id="services-title" kicker="Our services" title="Everyday care, done with respect" center />
          <ul className="pub-cards4">
            {Object.keys(CATEGORY_LABEL).map(c => {
              const price = [fromPrice(services, c, 'INR'), fromPrice(services, c, 'AED')].filter(Boolean).join(' · ')
              return (
                <li key={c} className="pub-card">
                  <CategoryArt category={c} />
                  <h3>{CATEGORY_LABEL[c]}</h3>
                  <p>{CATEGORY_TEXT[c]}</p>
                  {price && <p className="pub-from">From {price}</p>}
                </li>
              )
            })}
          </ul>
          <p className="pub-more is-center"><Link to="/services" className="btn btn-ghost pub-btn pub-btn-lg">All services and prices<Icon name="arrowRight" /></Link></p>
        </div>
      </section>

      <section className="pub-section" aria-labelledby="abroad-title">
        <div className="pub-wrap">
          <div className="pub-dark" data-reveal>
            <div className="pub-dark-copy">
              <p className="pub-eyebrow">For families abroad</p>
              <h2 id="abroad-title">Look after your parents in India — from wherever you are.</h2>
              <span className="pub-rule" aria-hidden="true" />
              {plan && (
                <>
                  <p className="pub-dark-price"><b>{money(plan.price)}</b> a month, for each parent</p>
                  <ul className="pub-ticks">
                    {planLines(plan).map(l => <li key={l.id}><Icon name="check" /><span>{l.count} × {l.name} every month</span></li>)}
                    <li><Icon name="check" /><span>One-tap SOS and a monthly summary</span></li>
                  </ul>
                </>
              )}
              <Link to="/families" className="btn btn-gold pub-btn pub-btn-lg">See how it works<Icon name="arrowRight" /></Link>
            </div>
            <div className="pub-dark-art"><FamilyAbroadScene /></div>
          </div>
        </div>
      </section>

      <div className="pub-section pub-section-last"><JoinBand /></div>
    </>
  )
}
