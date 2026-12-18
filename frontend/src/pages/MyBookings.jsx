import { formatPhone } from '../phone'
import { useCallback, useEffect, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { api, formatDate, priceText } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'
import VisitProgress from '../components/VisitProgress'
import VisitTimeline from '../components/VisitTimeline'
import Icon, { CategoryTile } from '../components/Icon'
import { useConfirm } from '../components/Dialog'
import { Avatar, Chip, EmptyState, Loading } from '../components/ui'

function Rate({ booking, onDone }) {
  const [rating, setRating] = useState(5)
  const [review, setReview] = useState('')
  const [error, setError] = useState('')
  const submit = async () => {
    try { onDone(await api(`/bookings/${booking.id}/rate`, { method: 'POST', body: { rating, review } })) }
    catch (e) { setError(e.message) }
  }
  return (
    <div className="rate">
      <b>How was the visit?</b>
      <div className="stars" role="radiogroup" aria-label="Rating">
        {[1, 2, 3, 4, 5].map(n => (
          <button key={n} type="button" role="radio" aria-checked={n === rating} aria-label={`${n} out of 5 stars`}
            className={n <= rating ? 'on' : ''} onClick={() => setRating(n)}><Icon name={n <= rating ? 'starFilled' : 'star'} /></button>
        ))}
        <span className="stars-text" aria-hidden="true">{rating} out of 5</span>
      </div>
      <label className="field">Anything to add? <span className="hint">Optional</span>
        <input value={review} onChange={e => setReview(e.target.value)} placeholder="Say something about the visit" /></label>
      <button className="btn btn-lg" onClick={submit}><Icon name="check" />Send my rating</button>
      <Alert>{error}</Alert>
    </div>
  )
}

export default function MyBookings() {
  const location = useLocation()
  const { user } = useAuth()
  const confirm = useConfirm()
  const isFamily = user.role === 'Family' // CR-019: visits of the parents this family member manages
  const [bookings, setBookings] = useState(null)
  const [error, setError] = useState('')
  const load = useCallback(() => api('/bookings/mine').then(setBookings).catch(e => setError(e.message)), [])
  useEffect(() => { load() }, [load])

  // CR-032: ❤ favourites per elder (caregiver ids), from the past-caregivers list.
  const [favourites, setFavourites] = useState({})
  const pastPath = elderId => (isFamily ? `/family/elders/${elderId}/caregivers/past` : '/caregivers/past')
  useEffect(() => {
    if (!bookings) return
    const elderIds = [...new Set(bookings.filter(b => b.status === 'Completed').map(b => b.elderId))]
    Promise.all(elderIds.map(id => api(pastPath(id)).then(list => [id, list.filter(c => c.favourite).map(c => c.caregiverId)])))
      .then(entries => setFavourites(Object.fromEntries(entries))).catch(() => {})
  }, [bookings, isFamily]) // eslint-disable-line react-hooks/exhaustive-deps
  const toggleFavourite = async (b, favourite) => {
    try {
      const path = isFamily ? `/family/elders/${b.elderId}/bookings/${b.id}/favourite` : `/bookings/${b.id}/favourite`
      const list = await api(path, { method: 'POST', body: { favourite } })
      setFavourites(f => ({ ...f, [b.elderId]: list.filter(c => c.favourite).map(c => c.caregiverId) }))
    } catch (e) { setError(e.message) }
  }

  const replace = b => setBookings(list => list.map(x => (x.id === b.id ? b : x)))
  const cancel = async b => {
    const yes = await confirm({ tone: 'danger', icon: 'calendar', title: 'Cancel this visit?',
      message: `${b.service.name} on ${formatDate(b.scheduledAt, b.country)} will be cancelled.`, yes: 'Yes, cancel the visit', no: 'No, keep it' })
    if (!yes) return
    try { replace(await api(`/bookings/${b.id}/cancel`, { method: 'POST' })) } catch (e) { setError(e.message) }
  }

  const upcoming = (bookings ?? []).filter(b => ['Requested', 'Accepted', 'InProgress'].includes(b.status))
  const past = (bookings ?? []).filter(b => !['Requested', 'Accepted', 'InProgress'].includes(b.status))
  const card = b => (
    <article key={b.id} className="card booking stack">
      <div className="visit-head">
        <CategoryTile category={b.service.category} />
        <div style={{ flex: 1, minWidth: 0 }}>
          <h3>{b.service.name}</h3>
          {isFamily && <p className="muted" style={{ margin: 0 }}>For <b>{b.elderName}</b></p>}
          <p className="visit-when"><Icon name="clock" size={22} /> {formatDate(b.scheduledAt, b.country)}</p>
        </div>
        <StatusBadge status={b.status} />
      </div>
      <VisitTimeline b={b} />
      {b.caregiverName && (
        <div className="person"><Avatar name={b.caregiverName} />
          <div className="who"><b>{b.caregiverName}</b><span className="muted">Caregiver{b.caregiverPhone ? ` · ${formatPhone(b.caregiverPhone)}` : ''}</span></div>
          {b.caregiverPhone && <a className="btn btn-lg" href={`tel:${b.caregiverPhone}`}><Icon name="phone" />Call</a>}
        </div>
      )}
      {b.cancelledCaregiverName && <p className="muted">Caregiver who was assigned: <b>{b.cancelledCaregiverName}</b></p>}
      <p className="muted" style={{ margin: 0 }}><Icon name="location" size={20} /> {b.address}</p>
      <p style={{ margin: 0 }}><Icon name="money" size={20} /> {priceText(b)}</p>
      {(b.womenOnly || b.preferredCaregiverName) && <div className="chips">
        {b.womenOnly && <Chip tone="primary" icon="user">Women caregivers only</Chip>}
        {b.preferredCaregiverName && <Chip tone="neutral" icon="heart">Asked for {b.preferredCaregiverName} first</Chip>}</div>}
      <VisitProgress b={b} />
      {['Requested', 'Accepted'].includes(b.status) && <button className="btn btn-lg btn-danger-ghost" onClick={() => cancel(b)}><Icon name="close" />Cancel this visit</button>}
      {b.status === 'Completed' && b.caregiverId && (favourites[b.elderId] ?? []).includes(b.caregiverId)
        ? <button className="btn btn-ghost btn-lg" onClick={() => toggleFavourite(b, false)}><Icon name="heartFilled" />{b.caregiverName} is a favourite (tap to remove)</button>
        : b.status === 'Completed' && b.caregiverId && <button className="btn btn-ghost btn-lg" onClick={() => toggleFavourite(b, true)}><Icon name="heart" />Save {b.caregiverName} as a favourite</button>}
      {b.status === 'Completed' && (b.rating
        ? <p>Your rating: <span className="stars-static" aria-hidden="true">{'★'.repeat(b.rating)}{'☆'.repeat(5 - b.rating)}</span> {b.rating} out of 5 {b.review && `“${b.review}”`}</p>
        : <Rate booking={b} onDone={replace} />)}
    </article>
  )

  return (
    <>
      <div className="page-head">
        <h1>{isFamily ? 'Visits for my parents' : 'My visits'}</h1>
        {!isFamily && <Link to="/book" className="btn btn-lg"><Icon name="plus" />Book a visit</Link>}
      </div>
      {location.state?.booked && <Alert type="success" title="Your visit is booked">“{location.state.booked}”{location.state.covered ? ' (included in the care plan)' : ''}. We are now finding a caregiver. You will see their name here.</Alert>}
      <Alert>{error}</Alert>
      {!bookings && !error && <Loading text="Loading your visits…" />}
      {bookings?.length === 0 && <EmptyState icon="calendar" title="No visits yet"
        action={<Link to={isFamily ? '/family' : '/book'} className="btn btn-lg"><Icon name="plus" />Book your first visit</Link>}>
        When you book a bath, a nurse or a helping hand, you will see it here, with the caregiver's name and phone number.</EmptyState>}
      {upcoming.length > 0 && <><h2>Coming up</h2><div className="list">{upcoming.map(card)}</div></>}
      {past.length > 0 && <><h2>Earlier visits</h2><div className="list">{past.map(card)}</div></>}
    </>
  )
}
