import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, CATEGORY_ICON, CATEGORY_LABEL, defaultVisitTime, hasTimeZone, money, paidUntil, priceIn, zonedToIso, zoneLabel } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import SosButton from '../components/SosButton'
import CheckInCard from '../components/CheckInCard'
import SupportBox from '../components/SupportBox'
import MedicineToday from '../components/MedicineToday'

/**
 * Elder: books for themselves. CR-019: a family member books for a parent they manage — pass `elder`
 * (the managed elder), `allowance` (the plan's visits used / included this month, empty without an active plan)
 * and `plan` (their current plan, if any).
 */
export default function BookService({ elder, allowance = [], plan = null }) {
  const { user: me } = useAuth()
  const user = elder ?? me // whose address, country and currency apply
  const navigate = useNavigate()
  const [services, setServices] = useState([])
  const [category, setCategory] = useState('All')
  const [selected, setSelected] = useState(null)
  // CR-013: the visit address starts as the elder's profile address and can be changed for this booking.
  const [form, setForm] = useState({
    // CR-024: the date/time is entered in the visit's local time (the elder's country), not the browser's.
    scheduledAt: defaultVisitTime(user.country), addressLine: user.addressLine ?? '', locality: user.locality ?? '', city: user.city ?? '',
    pincode: user.pincode ?? '', notes: '',
  })
  const set = key => e => setForm({ ...form, [key]: e.target.value })
  const isIndia = user.country === 'India' // CR-018: PIN code only in India; prices in the elder's currency
  const price = s => money(priceIn(s, user.currency))
  // CR-019: visits left in the plan this month (the server decides at booking time; this is only a hint).
  const planLeft = s => { const a = allowance.find(x => x.serviceId === s.id); return a ? Math.max(a.included - a.used, 0) : null }
  // CR-019 review: only visits inside the paid period are covered (the period end is exclusive).
  // CR-024 review: without a known country we can't tell what time the user means, so booking is blocked (no guessing).
  const timeZoneKnown = hasTimeZone(user.country)
  // CR-026: changing the address doesn't change the country, so only "contact us" helps here.
  const unknownZoneMessage = "We can't tell which country this visit is in, so we can't set its time. Please contact us."
  const outsidePaid = () => timeZoneKnown && plan?.status === 'Active' && plan.currentPeriodEnd &&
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
  useEffect(() => {
    if (!selected) return
    const onKey = e => { if (e.key === 'Escape') setSelected(null) }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [selected])

  const shown = category === 'All' ? services : services.filter(s => s.category === category)

  const book = async e => {
    e.preventDefault()
    if (!timeZoneKnown) return setError(unknownZoneMessage)
    setBusy(true); setError('')
    try {
      const body = { serviceId: selected.id, ...form, pincode: isIndia ? form.pincode : '', scheduledAt: zonedToIso(form.scheduledAt, user.country),
        womenOnly, preferredCaregiverId: preferredId ? Number(preferredId) : null }
      const b = await api(elder ? `/family/elders/${elder.id}/bookings` : '/bookings', { method: 'POST', body })
      navigate('/bookings', { state: { booked: selected.name, covered: b.coveredByPlan } })
    } catch (err) { setError(err.message) } finally { setBusy(false) }
  }

  return (
    <>
      <div className="page-head">
        <h1>{elder ? `What help does ${elder.fullName} need?` : 'What help do you need?'}</h1>
        <SosButton elder={elder} />
      </div>
      {/* CR-027 / CR-028: the elder's own home page */}
      {!elder && <>
        <CheckInCard />
        {/* CR-030: in-app reminders (browser notifications are a later change) */}
        <section className="card" aria-labelledby="meds-title" style={{ marginTop: '1rem' }}>
          <h2 id="meds-title" style={{ margin: 0 }}>Today's medicines</h2>
          <MedicineToday base="/medicines" mode="elder" />
        </section>
        <SupportBox country={user.country} />
      </>}
      <div className="tabs">
        {['All', ...Object.keys(CATEGORY_LABEL)].map(c => (
          <button key={c} className={category === c ? 'active' : ''} onClick={() => setCategory(c)}>
            {c === 'All' ? 'All services' : `${CATEGORY_ICON[c]} ${CATEGORY_LABEL[c]}`}
          </button>
        ))}
      </div>
      <Alert>{!selected && error}</Alert>
      <div className="grid3">
        {shown.map(s => (
          <div key={s.id} className={`card service ${selected?.id === s.id ? 'selected' : ''}`}>
            <div className="tag">{CATEGORY_ICON[s.category]} {CATEGORY_LABEL[s.category]}</div>
            <h3>{s.name}</h3>
            <p>{s.description}</p>
            <div className="service-foot">
              <span><b>{priceLabel(s)}</b> · {s.durationMinutes >= 60 ? `${s.durationMinutes / 60} hr` : `${s.durationMinutes} min`}</span>
              <button className="btn" onClick={() => { setSelected(s); setError('') }}>Book</button>
            </div>
          </div>
        ))}
      </div>

      {selected && (
        // CR-008: clicking outside no longer closes the form (easy to do by accident); Escape or "Go back" does.
        <div className="modal-backdrop">
          <form className="card modal form" role="dialog" aria-modal="true" aria-labelledby="book-title" onSubmit={book}>
            <h2 id="book-title">Book: {selected.name}</h2>
            <p className="muted">{planHint(selected)}</p>
            <label>Date & time ({zoneLabel(user.country, form.city || user.city)})<input type="datetime-local" required value={form.scheduledAt}
              onChange={e => setForm({ ...form, scheduledAt: e.target.value })} aria-describedby="time-hint" /></label>
            {elder && <p className="muted" id="time-hint">Enter the time as it will be in {form.city || elder.city}, where the visit takes place.</p>}
            <fieldset>
              <legend>Visit address</legend>
              <label>House / flat / street<input required maxLength={200} value={form.addressLine} onChange={set('addressLine')} /></label>
              <label>{isIndia ? 'Area / locality' : 'Area / community'}<input required maxLength={80} value={form.locality} onChange={set('locality')} /></label>
              <label>{isIndia ? 'City' : 'City / emirate'}<input required maxLength={80} value={form.city} onChange={set('city')} /></label>
              {isIndia && <label>PIN code<input required inputMode="numeric" pattern="\d{6}" maxLength={6} title="6 digits"
                value={form.pincode} onChange={set('pincode')} /></label>}
            </fieldset>
            <label className="toggle"><input type="checkbox" checked={womenOnly} onChange={e => setWomenOnly(e.target.checked)} /> Women caregivers only</label>
            {pastCaregivers.length > 0 && (
              <label>Who should we ask first?
                <select value={preferredId} onChange={e => setPreferredId(e.target.value)}>
                  <option value="">Anyone available</option>
                  {pastCaregivers.map(c => <option key={c.caregiverId} value={c.caregiverId}>{c.favourite ? '❤️ ' : ''}{c.name}</option>)}
                </select>
              </label>
            )}
            {preferredId && <p className="muted">We'll offer this visit to {pastCaregivers.find(c => String(c.caregiverId) === preferredId)?.name} first for up to 2 hours, then to all our verified caregivers.</p>}
            <label>Anything the caregiver should know?<textarea rows={3} placeholder="e.g. uses a walker, diabetic, hard of hearing"
              value={form.notes} onChange={e => setForm({ ...form, notes: e.target.value })} /></label>
            <Alert>{error || (!timeZoneKnown && unknownZoneMessage)}</Alert>
            <div className="row">
              <button className="btn btn-lg" disabled={busy || !timeZoneKnown}>{busy ? 'Booking…' : 'Confirm booking'}</button>
              <button type="button" className="btn btn-lg btn-ghost" onClick={() => setSelected(null)}>Go back</button>
            </div>
          </form>
        </div>
      )}
    </>
  )
}
