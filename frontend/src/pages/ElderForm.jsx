import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, COUNTRIES } from '../api'
import Alert from '../components/Alert'

const EMPTY = { fullName: '', phone: '', country: 'India', addressLine: '', locality: '', city: '', pincode: '', emergencyContact: '', careNotes: '' }

/** CR-019: add or edit a parent the family member manages. The parent does not get a login. */
export default function ElderForm() {
  const { id } = useParams()
  const navigate = useNavigate()
  const [form, setForm] = useState(EMPTY)
  const [loaded, setLoaded] = useState(!id)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const set = key => e => setForm({ ...form, [key]: e.target.value })
  const isIndia = form.country === 'India'

  useEffect(() => {
    if (!id) return
    api(`/family/elders/${id}`)
      .then(e => { setForm(Object.fromEntries(Object.keys(EMPTY).map(k => [k, e[k] ?? '']))); setLoaded(true) })
      .catch(e => setError(e.message))
  }, [id])

  const sending = useRef(false) // synchronous double-submit guard: one parent is added, not two
  const submit = async e => {
    e.preventDefault()
    if (sending.current) return
    sending.current = true
    setBusy(true); setError('')
    const body = { ...form, pincode: isIndia ? form.pincode : '' }
    try {
      await api(id ? `/family/elders/${id}` : '/family/elders', { method: id ? 'PUT' : 'POST', body })
      navigate('/family')
    } catch (err) { setError(err.message) } finally { sending.current = false; setBusy(false) }
  }

  return (
    <div className="card narrow">
      <h1>{id ? `Edit ${form.fullName || 'details'}` : 'Add a parent'}</h1>
      <Alert>{error}</Alert>
      {loaded && (
        <form onSubmit={submit} className="form">
          <label>Full name<input required minLength={2} maxLength={100} value={form.fullName} onChange={set('fullName')} /></label>
          <label>Their phone<input type="tel" required value={form.phone} onChange={set('phone')}
            placeholder={isIndia ? 'e.g. 98765 43210' : 'e.g. +971 50 123 4567'} /></label>
          <fieldset>
            <legend>Where do they live?</legend>
            <div className="segmented" role="radiogroup" aria-label="Country">
              {Object.entries(COUNTRIES).map(([c, { label }]) => (
                <button type="button" key={c} role="radio" aria-checked={form.country === c} className={form.country === c ? 'active' : ''}
                  onClick={() => setForm({ ...form, country: c })}>{label}</button>
              ))}
            </div>
          </fieldset>
          <fieldset>
            <legend>Home address (where caregivers visit)</legend>
            <label>House / flat / street<input required maxLength={200} value={form.addressLine} onChange={set('addressLine')} /></label>
            <label>{isIndia ? 'Area / locality' : 'Area / community'}<input required maxLength={80}
              placeholder={isIndia ? 'e.g. Kothrud' : 'e.g. Al Barsha 2'} value={form.locality} onChange={set('locality')} /></label>
            <label>{isIndia ? 'City' : 'City / emirate'}<input required maxLength={80}
              placeholder={isIndia ? 'e.g. Pune' : 'e.g. Dubai'} value={form.city} onChange={set('city')} /></label>
            {isIndia && <label>PIN code<input required inputMode="numeric" pattern="\d{6}" maxLength={6} title="6 digits"
              value={form.pincode} onChange={set('pincode')} /></label>}
            <p className="muted">Caregivers see only the area and city until they accept a visit.</p>
          </fieldset>
          <label>Emergency contact (name & phone)<input maxLength={200} value={form.emergencyContact} onChange={set('emergencyContact')}
            aria-describedby="ec-hint" /></label>
          <p className="muted" id="ec-hint">Leave empty to use your own name and phone.</p>
          <label>Health and mobility notes for caregivers (optional)<textarea rows={3} maxLength={500}
            placeholder="e.g. diabetic, uses a walking stick, hard of hearing" value={form.careNotes} onChange={set('careNotes')} /></label>
          <div className="row">
            <button className="btn btn-lg" disabled={busy}>{busy ? 'Saving…' : 'Save'}</button>
            <Link to="/family" className="btn btn-lg btn-ghost">Go back</Link>
          </div>
        </form>
      )}
    </div>
  )
}
