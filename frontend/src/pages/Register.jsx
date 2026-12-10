import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { useAuth, homeFor } from '../auth'
import { CATEGORY_LABEL } from '../api'
import Alert from '../components/Alert'

export default function Register() {
  const { register } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [form, setForm] = useState({
    role: params.get('role') === 'Caregiver' ? 'Caregiver' : 'Elder',
    fullName: '', email: '', phone: '', password: '', address: '', emergencyContact: '', skills: [], bio: '',
  })
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const set = key => e => setForm({ ...form, [key]: e.target.value })
  const toggleSkill = s => setForm({ ...form, skills: form.skills.includes(s) ? form.skills.filter(x => x !== s) : [...form.skills, s] })
  const isCaregiver = form.role === 'Caregiver'

  const submit = async e => {
    e.preventDefault()
    if (isCaregiver && form.skills.length === 0) return setError('Please pick at least one service you can provide.')
    setBusy(true); setError('')
    try { navigate(homeFor((await register(form)).role)) }
    catch (err) { setError(err.message) }
    finally { setBusy(false) }
  }

  return (
    <div className="card narrow">
      <h1>Create your account</h1>
      <div className="segmented" role="radiogroup" aria-label="Account type">
        {[['Elder', 'I need care (elder / family)'], ['Caregiver', 'I am a caregiver']].map(([r, label]) => (
          <button type="button" key={r} role="radio" aria-checked={form.role === r} className={form.role === r ? 'active' : ''}
            onClick={() => setForm({ ...form, role: r })}>{label}</button>
        ))}
      </div>
      <form onSubmit={submit} className="form">
        <label>Full name<input required minLength={2} value={form.fullName} onChange={set('fullName')} /></label>
        <label>Email<input type="email" required value={form.email} onChange={set('email')} /></label>
        <label>Phone<input type="tel" required value={form.phone} onChange={set('phone')} /></label>
        <label>Password
          <input type="password" required minLength={8} pattern="(?=.*[A-Za-z])(?=.*\d).{8,}" aria-describedby="pw-hint"
            title="At least 8 characters, with a letter and a number" value={form.password} onChange={set('password')} />
        </label>
        <p className="muted" id="pw-hint">At least 8 characters, with at least one letter and one number.</p>
        {!isCaregiver && <>
          <label>Home address<textarea required rows={2} value={form.address} onChange={set('address')} /></label>
          <label>Emergency contact (name & phone)<input value={form.emergencyContact} onChange={set('emergencyContact')} /></label>
        </>}
        {isCaregiver && <>
          <fieldset>
            <legend>Services I can provide</legend>
            {Object.entries(CATEGORY_LABEL).map(([key, label]) => (
              <label key={key} className="check"><input type="checkbox" checked={form.skills.includes(key)} onChange={() => toggleSkill(key)} /> {label}</label>
            ))}
          </fieldset>
          <label>About you (experience, certifications)<textarea rows={3} value={form.bio} onChange={set('bio')} /></label>
          <p className="muted">Our team verifies every caregiver before they can accept jobs.</p>
        </>}
        <Alert>{error}</Alert>
        <button className="btn btn-lg" disabled={busy}>{busy ? 'Creating…' : 'Create account'}</button>
      </form>
      <p>Already registered? <Link to="/login">Log in</Link></p>
    </div>
  )
}
