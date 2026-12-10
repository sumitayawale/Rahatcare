import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, CATEGORY_ICON, CATEGORY_LABEL, rupees } from '../api'
import { useAuth } from '../auth'
import Alert from '../components/Alert'
import SosButton from '../components/SosButton'

function defaultTime() {
  const d = new Date(Date.now() + 24 * 3600 * 1000)
  d.setMinutes(0, 0, 0); d.setHours(10)
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16)
}

export default function BookService() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const [services, setServices] = useState([])
  const [category, setCategory] = useState('All')
  const [selected, setSelected] = useState(null)
  const [form, setForm] = useState({ scheduledAt: defaultTime(), address: user.address, notes: '' })
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => { api('/services').then(setServices).catch(e => setError(e.message)) }, [])
  useEffect(() => {
    if (!selected) return
    const onKey = e => { if (e.key === 'Escape') setSelected(null) }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [selected])

  const shown = category === 'All' ? services : services.filter(s => s.category === category)

  const book = async e => {
    e.preventDefault()
    setBusy(true); setError('')
    try {
      await api('/bookings', { method: 'POST', body: { serviceId: selected.id, ...form, scheduledAt: new Date(form.scheduledAt).toISOString() } })
      navigate('/bookings', { state: { booked: selected.name } })
    } catch (err) { setError(err.message) } finally { setBusy(false) }
  }

  return (
    <>
      <div className="page-head">
        <h1>What help do you need?</h1>
        <SosButton />
      </div>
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
              <span><b>{rupees(s.price)}</b> · {s.durationMinutes >= 60 ? `${s.durationMinutes / 60} hr` : `${s.durationMinutes} min`}</span>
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
            <p className="muted">{rupees(selected.price)} — pay the caregiver after the visit</p>
            <label>Date & time<input type="datetime-local" required value={form.scheduledAt} onChange={e => setForm({ ...form, scheduledAt: e.target.value })} /></label>
            <label>Address<textarea required rows={2} value={form.address} onChange={e => setForm({ ...form, address: e.target.value })} /></label>
            <label>Anything the caregiver should know?<textarea rows={3} placeholder="e.g. uses a walker, diabetic, prefers a female caregiver"
              value={form.notes} onChange={e => setForm({ ...form, notes: e.target.value })} /></label>
            <Alert>{error}</Alert>
            <div className="row">
              <button className="btn btn-lg" disabled={busy}>{busy ? 'Booking…' : 'Confirm booking'}</button>
              <button type="button" className="btn btn-lg btn-ghost" onClick={() => setSelected(null)}>Go back</button>
            </div>
          </form>
        </div>
      )}
    </>
  )
}
