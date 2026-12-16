import { useCallback, useEffect, useState } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { api, CATEGORY_ICON, formatDate, priceText } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import StatusBadge from '../components/StatusBadge'
import VisitProgress from '../components/VisitProgress'
import SosButton from '../components/SosButton'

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
      <div className="stars" role="radiogroup" aria-label="Rating">
        {[1, 2, 3, 4, 5].map(n => (
          <button key={n} type="button" role="radio" aria-checked={n === rating} aria-label={`${n} out of 5 stars`}
            className={n <= rating ? 'on' : ''} onClick={() => setRating(n)}>★</button>
        ))}
        <span className="stars-text" aria-hidden="true">{rating} out of 5</span>
      </div>
      <input placeholder="Say something about the visit (optional)" value={review} onChange={e => setReview(e.target.value)} />
      <button className="btn" onClick={submit}>Submit rating</button>
      <Alert>{error}</Alert>
    </div>
  )
}

export default function MyBookings() {
  const location = useLocation()
  const { user } = useAuth()
  const isFamily = user.role === 'Family' // CR-019: visits of the parents this family member manages
  const [bookings, setBookings] = useState(null)
  const [error, setError] = useState('')
  const load = useCallback(() => api('/bookings/mine').then(setBookings).catch(e => setError(e.message)), [])
  useEffect(() => { load() }, [load])

  // CR-032: ❤️ favourites per elder (caregiver ids), from the past-caregivers list.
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
  const cancel = async id => {
    if (!window.confirm('Cancel this booking?')) return
    try { replace(await api(`/bookings/${id}/cancel`, { method: 'POST' })) } catch (e) { setError(e.message) }
  }

  return (
    <>
      <div className="page-head">
        <h1>{isFamily ? 'Visits for my parents' : 'My bookings'}</h1>
        {!isFamily && <SosButton />}
      </div>
      {location.state?.booked && <Alert type="success">“{location.state.booked}” booked{location.state.covered ? ' (included in the care plan)' : ''}! We are finding a caregiver.</Alert>}
      <Alert>{error}</Alert>
      {bookings?.length === 0 && <div className="card empty">No bookings yet. <Link to={isFamily ? '/family' : '/book'}>Book your first service →</Link></div>}
      <div className="list">
        {bookings?.map(b => (
          <div key={b.id} className="card booking">
            <div className="booking-head">
              <h3>{CATEGORY_ICON[b.service.category]} {b.service.name}</h3>
              <StatusBadge status={b.status} />
            </div>
            {isFamily && <p>For <b>{b.elderName}</b></p>}
            <p><b>{formatDate(b.scheduledAt, b.country)}</b> · {priceText(b)}</p>
            <p className="muted">{b.address}</p>
            {b.caregiverName && <p>Caregiver: <b>{b.caregiverName}</b> · <a href={`tel:${b.caregiverPhone}`}>📞 {b.caregiverPhone}</a></p>}
            {b.cancelledCaregiverName && <p className="muted">Caregiver who was assigned: <b>{b.cancelledCaregiverName}</b></p>}
            <VisitProgress b={b} />
            {['Requested', 'Accepted'].includes(b.status) && <button className="btn btn-ghost" onClick={() => cancel(b.id)}>Cancel booking</button>}
            {(b.womenOnly || b.preferredCaregiverName) && <p className="muted">
              {b.womenOnly && 'Women caregivers only'}{b.womenOnly && b.preferredCaregiverName && ' · '}
              {b.preferredCaregiverName && `Asked for ${b.preferredCaregiverName} first`}</p>}
            {b.status === 'Completed' && b.caregiverId && (favourites[b.elderId] ?? []).includes(b.caregiverId)
              ? <button className="btn btn-ghost" onClick={() => toggleFavourite(b, false)}>❤️ {b.caregiverName} is a favourite (remove)</button>
              : b.status === 'Completed' && b.caregiverId && <button className="btn btn-ghost" onClick={() => toggleFavourite(b, true)}>🤍 Save {b.caregiverName} as a favourite</button>}
            {b.status === 'Completed' && (b.rating
              ? <p>Your rating: <span className="stars-static" aria-hidden="true">{'★'.repeat(b.rating)}{'☆'.repeat(5 - b.rating)}</span> {b.rating} out of 5 {b.review && `“${b.review}”`}</p>
              : <Rate booking={b} onDone={replace} />)}
          </div>
        ))}
      </div>
    </>
  )
}
