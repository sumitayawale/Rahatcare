import { Link } from 'react-router-dom'
import Icon, { IconTile } from '../../components/Icon'
import { FamilyAbroadScene } from './art'
import { GetStarted, JoinBand, PlanCard, SectionHead, Steps, useCatalogue } from './shared'
import { usePageMeta, useReveal } from './usePublic'

/** Small static cards with made-up details, clearly labelled "Example". They are not live data. */
function Example({ icon, tone, title, children }) {
  return (
    <li className="pub-example">
      <span className="pub-example-tag">Example</span>
      <div className="pub-example-head"><IconTile name={icon} tone={tone} /><h3>{title}</h3></div>
      <div className="pub-example-body">{children}</div>
    </li>
  )
}

const FAQ = [
  ['What can a caregiver see before accepting a visit?',
    'Only the service, the time, the pay and the area. The name, full address and phone number are shown after they accept.'],
  ['Who can see my parent’s health card?',
    'Your parent, you, and our team. A caregiver can see it only while they are assigned to a visit that is accepted or in progress. It is never shown on open jobs.'],
  ['Who can see the arrival selfie?',
    'The caregiver takes a selfie when they arrive. You, our team and your parent can see it; the caregiver cannot. It is deleted after 30 days.'],
  ['What happens when my parent taps SOS?',
    'Our care team is alerted at once and follows up. The SOS screen also shows the emergency numbers for the country: in India 112 (ambulance 108 or 102), in the UAE ambulance 998, police 999 and fire 997.'],
  ['Do I need a card to start?',
    'No. Payment for the plan is arranged with our team, and the plan starts once payment is received.'],
  ['Does my parent need an account or a phone?',
    'No. You can add your parent from your own account, book visits for them and see their check-ins and medicines.'],
]

export default function Families() {
  const { plan } = useCatalogue()
  usePageMeta('RahatCare — For families abroad', 'Look after your parents in India from the UAE: verified caregivers, daily check-ins, medicine reminders and a monthly summary, in one care plan.')
  useReveal()
  return (
    <>
      <section className="pub-hero pub-hero-families" aria-labelledby="fam-title">
        <div className="pub-wrap pub-hero-grid">
          <div className="pub-hero-copy">
            <p className="pub-kicker"><Icon name="family" size={18} />For families abroad</p>
            <h1 id="fam-title">Look after your parents in India — from wherever you are.</h1>
            <p className="pub-lead">A monthly care plan with nurse visits, companion visits and a safety net. You see how your parent is doing, every day.</p>
            <div className="pub-cta-row">
              <GetStarted to="/register?role=Family">Sign up as a family</GetStarted>
              <a href="#plan" className="btn btn-ghost pub-btn pub-btn-hero">See the plan</a>
            </div>
          </div>
          <div className="pub-hero-art-wrap"><FamilyAbroadScene /></div>
        </div>
      </section>

      <section className="pub-section" aria-labelledby="plan-title">
        <div className="pub-wrap pub-split" data-reveal>
          <div>
            <SectionHead id="plan-title" kicker="The plan" title="One simple monthly plan" />
            <p className="pub-body">Pick the plan for each parent. Visits are done by verified caregivers in your parent’s own city, and our team is behind them.</p>
          </div>
          <PlanCard plan={plan} />
        </div>
      </section>

      <section className="pub-section pub-band-soft" aria-labelledby="how-title">
        <div className="pub-wrap" data-reveal>
          <SectionHead id="how-title" kicker="How it works" title="From sign-up to your first visit" center />
          <Steps items={[
            ['Sign up', 'Create a family account. It takes a few minutes.'],
            ['Add your parent', 'Enter their name, phone and home address once.'],
            ['Request the plan', 'Our team contacts you to arrange payment.'],
            ['Visits happen, you stay in the loop', 'You see check-ins, medicines and each visit.'],
          ]} />
        </div>
      </section>

      <section className="pub-section" aria-labelledby="see-title">
        <div className="pub-wrap" data-reveal>
          <SectionHead id="see-title" kicker="What you see" title="Peace of mind, every day" center>
            These small cards are examples with made-up details, to show what your screen looks like.</SectionHead>
          <ul className="pub-examples">
            <Example icon="checkCircle" tone="ok" title="Daily “I’m OK”">
              <p className="pub-ex-big"><Icon name="check" />Mum said “I’m OK” today</p>
              <p className="pub-hint">Shown on your parent’s card each day.</p>
            </Example>
            <Example icon="pill" tone="accent" title="Medicine reminders">
              <p className="pub-ex-big">2 of 2 taken today</p>
              <p className="pub-hint">Morning tablets — taken<br />Evening tablets — due 8:00 pm</p>
            </Example>
            <Example icon="location" title="Caregiver arrived">
              <p className="pub-ex-big">Arrived at 10:02 am</p>
              <p className="pub-hint">With the arrival selfie, and when the visit is done.</p>
            </Example>
            <Example icon="document" tone="gold" title="Monthly summary">
              <p className="pub-ex-big">4 of 4 nurse visits</p>
              <p className="pub-hint">7 of 8 companion visits used this month.</p>
            </Example>
          </ul>
        </div>
      </section>

      <section className="pub-section pub-band-soft" aria-labelledby="faq-title">
        <div className="pub-wrap pub-narrow" data-reveal>
          <SectionHead id="faq-title" kicker="Questions" title="Good to know" center />
          <div className="pub-faq">
            {FAQ.map(([q, a]) => (
              <details key={q}>
                <summary><span>{q}</span><Icon name="plus" size={22} /></summary>
                <p>{a}</p>
              </details>
            ))}
          </div>
        </div>
      </section>

      <section className="pub-section" aria-labelledby="cta-title">
        <div className="pub-wrap">
          <div className="pub-dark pub-dark-center" data-reveal>
            <h2 id="cta-title">Ready to look after your parents?</h2>
            <span className="pub-rule" aria-hidden="true" />
            <p>Sign up and add your parent. Our team will contact you to arrange the plan.</p>
            <div className="pub-cta-row is-center">
              <GetStarted className="btn btn-gold pub-btn pub-btn-hero" to="/register?role=Family">Sign up as a family</GetStarted>
              <Link to="/services" className="btn pub-btn pub-btn-hero pub-btn-onDark">See all services</Link>
            </div>
          </div>
        </div>
      </section>
      <div className="pub-section pub-section-last"><JoinBand /></div>
    </>
  )
}
