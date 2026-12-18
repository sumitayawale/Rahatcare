import { useState } from 'react'
import { Link } from 'react-router-dom'
import { CATEGORY_LABEL, money } from '../../api'
import Icon from '../../components/Icon'
import { Skeleton } from '../../components/ui'
import { CategoryArt } from './art'
import { CATEGORY_TEXT, GetStarted, SectionHead, Steps, durationText, useCatalogue } from './shared'
import { usePageMeta, useReveal } from './usePublic'

const MARKETS = [['INR', 'India', '₹'], ['AED', 'UAE', 'AED']]

export default function Services() {
  const { services, retry } = useCatalogue()
  const [currency, setCurrency] = useState('INR') // remembered in component state only
  usePageMeta('RahatCare — Services and prices', 'See every home-care service RahatCare offers in India and the UAE — bathing, nursing, physiotherapy and everyday help — with plain prices.')
  useReveal()
  const list = Array.isArray(services) ? services : []
  return (
    <>
      <section className="pub-pagehead" aria-labelledby="svc-title">
        <div className="pub-wrap pub-pagehead-grid">
         <div>
          <p className="pub-kicker"><Icon name="hands" size={18} />Services and prices</p>
          <h1 id="svc-title">Care at home, with clear prices.</h1>
          <p className="pub-lead">Every visit is by a verified caregiver. Pick the country your parent lives in to see the price for each visit.</p>
          <div className="pub-toggle" role="group" aria-label="Show prices for">
            {MARKETS.map(([code, name, sym]) => (
              <button key={code} type="button" aria-pressed={currency === code} onClick={() => setCurrency(code)}>
                <span>{name}</span><span className="pub-toggle-sym">{sym}</span>
              </button>
            ))}
          </div>
          <p className="pub-hint" aria-live="polite">Showing prices in {currency === 'INR' ? 'Indian rupees (₹), for visits in India' : 'UAE dirhams (AED), for visits in the UAE'}. Prices are per visit.</p>
         </div>
         <div className="pub-pagehead-art" aria-hidden="true">{Object.keys(CATEGORY_LABEL).map(c => <CategoryArt key={c} category={c} />)}</div>
        </div>
      </section>

      <div className={`pub-wrap pub-svc-wrap${services === null ? ' is-loading' : ''}`}>
        {services === null && <div className="stack" role="status" aria-label="Loading services"><Skeleton height={180} /><Skeleton height={180} /></div>}
        {services === 'error' && (
          <div className="pub-error" role="alert">
            <p><b>We could not load the prices just now.</b> Please check your connection and try again.</p>
            <button type="button" className="btn pub-btn" onClick={retry}><Icon name="refresh" />Try again</button>
          </div>
        )}
        {Object.keys(CATEGORY_LABEL).map(c => {
          const items = list.filter(s => s.category === c)
          if (!items.length) return null
          return (
            <section key={c} className="pub-cat" aria-labelledby={`cat-${c}`}>
              <div className="pub-cat-head">
                <CategoryArt category={c} />
                <div><h2 id={`cat-${c}`}>{CATEGORY_LABEL[c]}</h2><p>{CATEGORY_TEXT[c]}</p></div>
              </div>
              <ul className="pub-svc-list">
                {items.map(s => {
                  const price = s.prices.find(p => p.currency === currency)
                  return (
                    <li key={s.id} className="pub-svc">
                      <div className="pub-svc-text">
                        <h3>{s.name}</h3>
                        <p>{s.description}</p>
                        <span className="chip chip-neutral"><Icon name="clock" />{durationText(s.durationMinutes)}</span>
                      </div>
                      <p className="pub-svc-price">{price ? <b>{money(price)}</b> : <span className="pub-hint">Not offered here</span>}<span>per visit</span></p>
                    </li>
                  )
                })}
              </ul>
            </section>
          )
        })}
      </div>

      <section className="pub-section pub-band-soft" id="how-booking" aria-labelledby="book-title">
        <div className="pub-wrap" data-reveal>
          <SectionHead id="book-title" kicker="How booking works" title="Booked in a few taps" center />
          <Steps items={[
            ['Choose a service and a time', 'Big, simple steps. Or ask us to call you and we will help.'],
            ['A verified caregiver accepts', 'You see their name and phone number before the visit.'],
            ['Care at home — then pay', 'Pay the caregiver after the visit. Care plan visits are included in the plan.'],
          ]} />
          <div className="pub-cta-row is-center">
            <GetStarted />
            <Link to="/families" className="btn btn-ghost pub-btn pub-btn-hero">Arranging care from abroad?</Link>
          </div>
        </div>
      </section>
    </>
  )
}
