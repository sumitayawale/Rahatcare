import { useEffect, useMemo, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { addDays, api, CATEGORY_LABEL, defaultVisitTime, formatDate, hasTimeZone, localNow, money, paidUntil, priceIn, zonedToIso, zoneLabel } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import Icon, { CATEGORY_ICONS, CategoryTile } from '../components/Icon'
import { Loading } from '../components/ui'

const STEPS = ['What do you need?', 'When should we come?', 'Check and confirm']
// "Another day or time": time chips in the visit's local time.
const TIME_GROUPS = [['Morning', ['09:00', '10:00', '11:00']], ['Afternoon', ['14:00', '15:00', '16:00']], ['Evening', ['17:00', '18:00', '19:00']]]
const clock = hhmm => { const [h, m] = hhmm.split(':').map(Number); return `${((h + 11) % 12) + 1}:${String(m).padStart(2, '0')} ${h < 12 ? 'am' : 'pm'}` }
const dayLabel = (date, today) => date === today ? 'Today' : date === addDays(today, 1) ? 'Tomorrow'
  : new Date(`${date}T00:00:00Z`).toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' })
const duration = m => (m >= 60 ? `${m / 60} ${m === 60 ? 'hour' : 'hours'}` : `${m} minutes`)

/**
 * CR-034: booking as a 3-step wizard (what → when → check and confirm). Nothing typed is lost on Back.
 * Elder: books for themselves. CR-019: a family member books for a parent they manage — pass `elder`
 * (the managed elder), `allowance` (the plan's visits used / included this month, empty without an active plan)
 * and `plan` (their current plan, if any). Every earlier rule is kept: CR-013 address, CR-018 country/currency/PIN,
 * CR-019 plan hints, CR-024 times in the visit's zone, CR-032 women-only and preferred caregiver.
 */
export default function BookService({ elder, allowance = [], plan = null }) {
  const { user: me } = useAuth()
  const user = elder ?? me // whose address, country and currency apply
  const navigate = useNavigate()
  const [services, setServices] = useState(null)
  const [category, setCategory] = useState('All')
  const [selected, setSelected] = useState(null)
  const [step, setStep] = useState(0)
  // CR-013: the visit address starts as the elder's profile address and can be changed for this booking.
  const [form, setForm] = useState({
    // CR-024: the date/time is entered in the visit's local time (the elder's country), not the browser's.
    scheduledAt: '', addressLine: user.addressLine ?? '', locality: user.locality ?? '', city: user.city ?? '',
    pincode: user.pincode ?? '', notes: '',
  })
  const [timeChoice, setTimeChoice] = useState('')
  const [customTime, setCustomTime] = useState(defaultVisitTime(user.country))
  const [editAddress, setEditAddress] = useState(false)
  const set = key => e => setForm({ ...form, [key]: e.target.value })
  const isIndia = user.country === 'India' // CR-018: PIN code only in India; prices in the elder's currency
  const price = s => money(priceIn(s, user.currency))
  // CR-019: visits left in the plan this month (the server decides at booking time; this is only a hint).
  const planLeft = s => { const a = allowance.find(x => x.serviceId === s.id); return a ? Math.max(a.included - a.used, 0) : null }
  // CR-024 review: without a known country we can't tell what time the user means, so booking is blocked (no guessing).
  const timeZoneKnown = hasTimeZone(user.country)
  // CR-026: changing the address doesn't change the country, so only "contact us" helps here.
  const unknownZoneMessage = "We can't tell which country this visit is in, so we can't set its time. Please contact us."
  // CR-019 review: only visits inside the paid period are covered (the period end is exclusive).
  const outsidePaid = () => timeZoneKnown && form.scheduledAt && plan?.status === 'Active' && plan.currentPeriodEnd &&
    new Date(zonedToIso(form.scheduledAt, user.country)) >= new Date(plan.currentPeriodEnd.endsWith('Z') ? plan.currentPeriodEnd : plan.currentPeriodEnd + 'Z')
  const planHint = s => {
    const normal = `${price(s)} — pay the caregiver after the visit`
    if (planLeft(s) === null) return normal
    if (outsidePaid()) return `Not covered: plan paid until ${paidUntil(plan.currentPeriodEnd, elder.country)}. ${normal}`
    if (planLeft(s) > 0) return `Included in ${elder.fullName.split(' ')[0]}'s care plan — nothing extra to pay (${planLeft(s)} left this month)`
    return `This month's plan visits are used up. ${normal}`
  }
  const priceLabel = s => (planLeft(s) > 0 ? `Included in plan (${planLeft(s)} left this month)` : price(s))
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const headingRef = useRef(null)
  const detailsRef = useRef(null)
  const sending = useRef(false) // synchronous double-submit guard: two taps in the same instant send one request

  useEffect(() => { api('/services').then(setServices).catch(e => setError(e.message)) }, [])
  // CR-032: "Women caregivers only" (pre-ticked from the saved preference) and "Ask <name> first" (past caregivers).
  const choiceBase = elder ? `/family/elders/${elder.id}` : ''
  const [womenOnly, setWomenOnly] = useState(false)
  const [pastCaregivers, setPastCaregivers] = useState([])
  const [preferredId, setPreferredId] = useState('')
  useEffect(() => {
    api(`${choiceBase}/preferences`).then(p => setWomenOnly(p.womenCaregiversOnly)).catch(() => {})
    api(`${choiceBase}/caregivers/past`).then(setPastCaregivers).catch(() => {})
  }, [choiceBase])

  // Quick time choices, worked out in the visit's local time (CR-024). "Today evening" only if it is at least an hour away;
  // the server still checks the 30-minute minimum and its message is shown as it is.
  const now = useMemo(() => localNow(user.country), [user.country])
  const minutesNow = now.hour * 60 + now.minute
  const tomorrow = addDays(now.date, 1)
  const quickTimes = [
    ...(minutesNow + 60 <= 18 * 60 ? [['today-evening', 'Today evening', '6:00 pm', `${now.date}T18:00`]] : []),
    ['tomorrow-morning', 'Tomorrow morning', '10:00 am', `${tomorrow}T10:00`],
    ['tomorrow-afternoon', 'Tomorrow afternoon', '3:00 pm', `${tomorrow}T15:00`],
    ['tomorrow-evening', 'Tomorrow evening', '6:00 pm', `${tomorrow}T18:00`],
  ]
  const days = Array.from({ length: 14 }, (_, i) => addDays(now.date, i))
  const tooSoon = (date, hhmm) => date === now.date && Number(hhmm.slice(0, 2)) * 60 + Number(hhmm.slice(3, 5)) < minutesNow + 30

  const go = n => { setError(''); setStep(n); requestAnimationFrame(() => headingRef.current?.focus()) }
  const chooseService = s => { setSelected(s); go(1) }
  const chooseTime = (key, value) => { setTimeChoice(key); setForm(f => ({ ...f, scheduledAt: value })) }
  const setCustom = value => { setCustomTime(value); setForm(f => ({ ...f, scheduledAt: value })) }
  const nextFromTime = () => {
    if (!timeZoneKnown) return setError(unknownZoneMessage)
    if (!form.scheduledAt) return setError('Please choose when you would like the visit.')
    go(2)
  }

  const book = async () => {
    if (!timeZoneKnown) return setError(unknownZoneMessage)
    if (!detailsRef.current?.checkValidity()) { // show the address fields, then point at what is missing
      setEditAddress(true)
      requestAnimationFrame(() => detailsRef.current?.reportValidity())
      return
    }
    if (sending.current) return
    sending.current = true
    setBusy(true); setError('')
    try {
      const body = { serviceId: selected.id, ...form, pincode: isIndia ? form.pincode : '', scheduledAt: zonedToIso(form.scheduledAt, user.country),
        womenOnly, preferredCaregiverId: preferredId ? Number(preferredId) : null }
      const b = await api(elder ? `/family/elders/${elder.id}/bookings` : '/bookings', { method: 'POST', body })
      navigate('/bookings', { state: { booked: selected.name, covered: b.coveredByPlan } })
    } catch (err) { setError(err.message) } finally { sending.current = false; setBusy(false) }
  }

  const shown = (services ?? []).filter(s => category === 'All' || s.category === category)
  const where = [form.addressLine, form.locality, form.city, isIndia ? form.pincode : ''].filter(Boolean).join(', ')
  const preferredName = pastCaregivers.find(c => String(c.caregiverId) === preferredId)?.name
  const customDay = customTime.slice(0, 10), customClock = customTime.slice(11, 16)
  // Keep the chosen time when changing day, unless it is too soon today: then the first time that still works.
  const pickClock = d => { const c = customClock || '10:00'; return !tooSoon(d, c) ? c : (TIME_GROUPS.flatMap(g => g[1]).find(t => !tooSoon(d, t)) ?? c) }
  const extras = [form.notes && 'a note', womenOnly && 'women caregivers only', preferredName && `ask ${preferredName} first`].filter(Boolean)

  return (
    <>
      <div className="page-head">
        <h1>{elder ? `Book a visit for ${elder.fullName}` : 'Book a visit'}</h1>
      </div>
      <div className="steps" aria-live="polite">
        <span className="steps-label">Step {step + 1} of 3: {STEPS[step]}</span>
        <div className="steps-bar" aria-hidden="true"><span style={{ width: `${((step + 1) / 3) * 100}%` }} /></div>
      </div>
      <h2 ref={headingRef} tabIndex={-1} style={{ marginTop: 0 }}>{STEPS[step]}</h2>

      {step === 0 && (
        <>
          <div className="tabs" role="group" aria-label="Type of help">
            {['All', ...Object.keys(CATEGORY_LABEL)].map(c => (
              <button key={c} type="button" className="pill" aria-pressed={category === c} onClick={() => setCategory(c)}>
                {c !== 'All' && <Icon name={CATEGORY_ICONS[c]} />}{c === 'All' ? 'Everything' : CATEGORY_LABEL[c]}
              </button>
            ))}
          </div>
          <Alert>{error}</Alert>
          {!services && !error && <Loading text="Loading services…" />}
          <div className="grid3">
            {shown.map(s => (
              <article key={s.id} className={`card service-card ${selected?.id === s.id ? 'selected' : ''}`}>
                <div className="service-top">
                  <CategoryTile category={s.category} />
                  <div><span className="tag">{CATEGORY_LABEL[s.category]}</span><h3>{s.name}</h3></div>
                </div>
                <p>{s.description}</p>
                <div className="service-meta">
                  <span className="price">{priceLabel(s)}</span>
                  <span className="muted"><Icon name="clock" size={20} /> {duration(s.durationMinutes)}</span>
                </div>
                <button type="button" className="btn btn-lg btn-block" onClick={() => chooseService(s)} aria-label={`Choose ${s.name}`}>
                  Choose<Icon name="arrowRight" /></button>
              </article>
            ))}
          </div>
        </>
      )}

      {step === 1 && selected && (
        <div className="stack">
          <p className="muted" style={{ margin: 0 }}><b>{selected.name}</b> · times are in {zoneLabel(user.country, form.city || user.city)}</p>
          <div className="choice-grid" role="radiogroup" aria-label="When">
            {quickTimes.map(([key, label, time, value]) => (
              <button key={key} type="button" role="radio" aria-checked={timeChoice === key} className="choice-card" onClick={() => chooseTime(key, value)}>
                <Icon name={key.endsWith('morning') ? 'sun' : key.endsWith('evening') ? 'moon' : 'calendar'} size={32} />
                <span><b>{label}</b><span className="hint">{time}</span></span>
              </button>
            ))}
            <button type="button" role="radio" aria-checked={timeChoice === 'other'} className="choice-card" onClick={() => chooseTime('other', customTime)}>
              <Icon name="clock" size={32} /><span><b>Another day or time</b><span className="hint">Pick a day and a time</span></span>
            </button>
          </div>
          {timeChoice === 'other' && (
            <section className="card stack" aria-labelledby="pick-title">
              <h3 id="pick-title" style={{ margin: 0 }}>Pick a day</h3>
              <div className="chip-picker" role="group" aria-label="Day">
                {days.map(d => (
                  <button key={d} type="button" className="pick" aria-pressed={customDay === d} onClick={() => setCustom(`${d}T${pickClock(d)}`)}>{dayLabel(d, now.date)}</button>
                ))}
              </div>
              <h3 style={{ margin: 0 }}>Pick a time</h3>
              {TIME_GROUPS.map(([group, times]) => (
                <div key={group} className="time-group" role="group" aria-label={group}>
                  <span className="time-group-label" aria-hidden="true">{group}</span>
                  <div className="chip-picker">
                    {times.map(t => {
                      const soon = tooSoon(customDay, t)
                      return <button key={t} type="button" className="pick" aria-pressed={customClock === t} aria-disabled={soon || undefined}
                        onClick={() => { if (!soon) setCustom(`${customDay}T${t}`) }}>{clock(t)}{soon && <span className="sr-only"> (too soon)</span>}</button>
                    })}
                  </div>
                </div>
              ))}
              <details className="more">
                <summary><Icon name="edit" size={22} />Exact time</summary>
                <label className="field" style={{ marginTop: 'var(--sp-3)' }}>Date & time ({zoneLabel(user.country, form.city || user.city)})
                  <input type="datetime-local" required value={customTime} aria-describedby="time-hint" onChange={e => setCustom(e.target.value)} />
                  {elder && <span className="hint" id="time-hint">Enter the time as it will be in {form.city || elder.city}, where the visit takes place.</span>}
                </label>
              </details>
              {customTime && timeZoneKnown && <p className="chosen" role="status"><Icon name="checkCircle" size={24} />{formatDate(zonedToIso(customTime, user.country), user.country)}</p>}
            </section>
          )}
          {form.scheduledAt && planLeft(selected) !== null && <Alert type="info" title="Care plan">{planHint(selected)}</Alert>}
          <Alert>{error || (!timeZoneKnown && unknownZoneMessage)}</Alert>
        </div>
      )}

      {step === 2 && selected && (
        <form ref={detailsRef} className="stack" onSubmit={e => { e.preventDefault(); book() }}>
          <section className="card summary card-accent" aria-label="Your visit">
            <div className="card-head"><CategoryTile category={selected.category} /><h3>{selected.name}</h3></div>
            <dl>
              {elder && <><dt>For</dt><dd>{elder.fullName}</dd></>}
              <dt>Cost</dt><dd>{planHint(selected)}</dd>
              <dt>How long</dt><dd>{duration(selected.durationMinutes)}</dd>
              <dt>When</dt><dd className="dd-action"><span>{timeZoneKnown && form.scheduledAt ? formatDate(zonedToIso(form.scheduledAt, user.country), user.country) : '—'}</span>
                <button type="button" className="btn btn-ghost" onClick={() => go(1)} aria-label="Change the time"><Icon name="edit" />Change</button></dd>
              <dt>Where</dt><dd className="dd-action"><span>{where || 'No address yet'}</span>
                {!editAddress && <button type="button" className="btn btn-ghost" onClick={() => setEditAddress(true)} aria-label="Change the address"><Icon name="edit" />Change</button>}</dd>
            </dl>
            <fieldset hidden={!editAddress} style={{ border: 0, padding: 0, marginTop: 'var(--sp-3)' }}>
              <legend className="sr-only">Visit address</legend>
              <div className="form" style={{ margin: 0 }}>
                <label>House / flat / street<input required maxLength={200} value={form.addressLine} onChange={set('addressLine')} /></label>
                <label>{isIndia ? 'Area / locality' : 'Area / community'}<input required maxLength={80} value={form.locality} onChange={set('locality')} /></label>
                <label>{isIndia ? 'City' : 'City / emirate'}<input required maxLength={80} value={form.city} onChange={set('city')} /></label>
                {isIndia && <label>PIN code<input required inputMode="numeric" pattern="\d{6}" maxLength={6} title="6 digits"
                  value={form.pincode} onChange={set('pincode')} /></label>}
              </div>
            </fieldset>
          </section>
          <details className="card more-card">
            <summary><Icon name="plus" size={24} /><span>Anything else we should know?{extras.length > 0 && <span className="hint"> — {extras.join(', ')}</span>}</span></summary>
            <div className="stack" style={{ marginTop: 'var(--sp-4)' }}>
              <label className="field">A note for the caregiver <span className="hint">Optional</span>
                <textarea rows={3} placeholder="e.g. uses a walker, has diabetes, hard of hearing" value={form.notes} onChange={set('notes')} />
              </label>
              <label className="toggle"><input type="checkbox" checked={womenOnly} onChange={e => setWomenOnly(e.target.checked)} /> Women caregivers only</label>
              {pastCaregivers.length > 0 && (
                <label className="field">Who should we ask first?
                  <select value={preferredId} onChange={e => setPreferredId(e.target.value)}>
                    <option value="">Anyone available</option>
                    {pastCaregivers.map(c => <option key={c.caregiverId} value={c.caregiverId}>{c.name}{c.favourite ? ' (favourite)' : ''}</option>)}
                  </select>
                </label>
              )}
              {preferredId && <p className="muted">We will ask {preferredName} first, for up to 2 hours. Then we ask all our verified caregivers.</p>}
            </div>
          </details>
          {planLeft(selected) !== null && <Alert type="info" title="Care plan">{planHint(selected)}</Alert>}
          <Alert>{error || (!timeZoneKnown && unknownZoneMessage)}</Alert>
          <button type="submit" hidden aria-hidden="true" tabIndex={-1} />
        </form>
      )}

      {step > 0 && (
        <div className="wizard-nav">
          <button type="button" className="btn btn-xl btn-ghost" onClick={() => go(step - 1)}><Icon name="arrowLeft" />Back</button>
          {step === 1 && <button type="button" className="btn btn-xl" onClick={nextFromTime} disabled={!timeZoneKnown}>Next<Icon name="arrowRight" /></button>}
          {step === 2 && <button type="button" className="btn btn-xl btn-confirm" onClick={book} disabled={busy || !timeZoneKnown}>
            {busy ? 'Booking…' : 'Yes, book this visit'}<Icon name="check" /></button>}
        </div>
      )}
    </>
  )
}
