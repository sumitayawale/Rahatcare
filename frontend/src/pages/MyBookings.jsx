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
            {b.status === 'Completed' && (b.rating
              ? <p>Your rating: <span className="stars-static" aria-hidden="true">{'★'.repeat(b.rating)}{'☆'.repeat(5 - b.rating)}</span> {b.rating} out of 5 {b.review && `“${b.review}”`}</p>
              : <Rate booking={b} onDone={replace} />)}
          </div>
        ))}
      </div>
    </>
  )
}
