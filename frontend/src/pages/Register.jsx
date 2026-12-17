import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { useAuth, homeFor } from '../auth'
import { CATEGORY_LABEL, COUNTRIES, GENDERS } from '../api'
import Alert from '../components/Alert'
import Icon, { IconTile } from '../components/Icon'
import { PasswordInput } from './Login'
import { usePageMeta } from './public/usePublic'

const ROLES = [
  ['Elder', 'I need care', 'Book help at home for myself.', 'user', 'Nursing'],
  ['Family', "I'm arranging care for a parent", 'Book visits and follow your mother or father, even from abroad.', 'family', 'accent'],
  ['Caregiver', "I'm a caregiver", 'Offer bathing, nursing, physiotherapy or a helping hand.', 'hands', 'Bathing'],
]

export default function Register() {
  const { register } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [form, setForm] = useState({
    role: ['Caregiver', 'Family'].includes(params.get('role')) ? params.get('role') : 'Elder',
    country: 'India',
    fullName: '', email: '', phone: '', password: '', addressLine: '', locality: '', city: '', pincode: '', emergencyContact: '', skills: [], bio: '', gender: '',
  })
  const [chosen, setChosen] = useState(['Caregiver', 'Family', 'Elder'].includes(params.get('role')))
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  usePageMeta('RahatCare — Sign up', 'Create a RahatCare account: book care for yourself, arrange care for a parent, or join as a caregiver.')
  const set = key => e => setForm({ ...form, [key]: e.target.value })
  const toggleSkill = s => setForm({ ...form, skills: form.skills.includes(s) ? form.skills.filter(x => x !== s) : [...form.skills, s] })
  const isCaregiver = form.role === 'Caregiver'
  const isFamily = form.role === 'Family' // CR-019: no home address needed; parents are added after sign-up
  const isIndia = form.country === 'India'

  const submit = async e => {
    e.preventDefault()
    if (isCaregiver && form.skills.length === 0) return setError('Please pick at least one service you can provide.')
    if (isCaregiver && !form.gender) return setError('Please choose Female, Male or Prefer not to say.')
    setBusy(true); setError('')
    // CR-018: the UAE has no PIN codes, so none is sent for UAE addresses.
    const body = isFamily
      ? { ...form, addressLine: '', locality: '', city: '', pincode: '', emergencyContact: '' }
      : { ...form, pincode: isIndia ? form.pincode : '' }
    body.gender = isCaregiver ? form.gender : null // CR-032: caregivers only
    try { navigate(homeFor((await register(body)).role)) }
    catch (err) { setError(err.message) }
    finally { setBusy(false) }
  }

  if (!chosen) {
    return (
      <div className="auth-wrap">
        <h1>Create your account</h1>
        <p className="muted">Step 1 of 2 — who is this account for?</p>
        <div className="stack" role="radiogroup" aria-label="Account type">
          {ROLES.map(([r, title, text, icon, tone]) => (
            <button key={r} type="button" role="radio" aria-checked={form.role === r} className="choice-card"
              onClick={() => { setForm({ ...form, role: r }); setChosen(true) }}>
              <IconTile name={icon} tone={tone} /><span><b>{title}</b><span className="hint">{text}</span></span>
              <Icon name="arrowRight" size={28} />
            </button>
          ))}
        </div>
        <p>Already registered? <Link to="/login">Log in</Link></p>
      </div>
    )
  }
  const roleTitle = ROLES.find(r => r[0] === form.role)?.[1]

  return (
    <div className="auth-wrap">
      <div className="card">
      <button type="button" className="btn btn-quiet" onClick={() => setChosen(false)}><Icon name="arrowLeft" />Change account type</button>
      <h1>Create your account</h1>
      <p className="muted">Step 2 of 2 — <b>{roleTitle}</b></p>
      <form onSubmit={submit} className="form">
        <label>Full name<input required minLength={2} value={form.fullName} onChange={set('fullName')} /></label>
        <label>Email<input type="email" required value={form.email} onChange={set('email')} /></label>
        {/* CR-018: launch markets India and UAE; prices and currency follow the country. */}
        <fieldset>
          <legend>Where do you live?</legend>
          <div className="segmented" role="radiogroup" aria-label="Country">
            {Object.entries(COUNTRIES).map(([c, { label }]) => (
              <button type="button" key={c} role="radio" aria-checked={form.country === c} className={form.country === c ? 'active' : ''}
                onClick={() => setForm({ ...form, country: c })}>{label}</button>
            ))}
          </div>
        </fieldset>
        <label>Phone<input type="tel" required value={form.phone} onChange={set('phone')} aria-describedby="phone-hint"
          placeholder={isIndia ? 'e.g. 98765 43210' : 'e.g. +971 50 123 4567'} /></label>
        <p className="muted" id="phone-hint">Mobile number. Include the country code (e.g. +91, +971, +44) if it is from another country.</p>
        <PasswordInput required minLength={8} pattern="(?=.*[A-Za-z])(?=.*\d).{8,}" aria-describedby="pw-hint" autoComplete="new-password"
          title="At least 8 characters, with a letter and a number" value={form.password} onChange={set('password')}
          hint="At least 8 characters, with at least one letter and one number." />
        {isFamily && <p className="muted">After signing up you can add your parent's details and their home address.</p>}
        {form.role === 'Elder' && <>
          {/* CR-013: structured address. Only the area and city are shown to caregivers before they accept a job. */}
          <fieldset>
            <legend>Home address</legend>
            <label>House / flat / street<input required maxLength={200} autoComplete="street-address" value={form.addressLine} onChange={set('addressLine')} /></label>
            <label>{isIndia ? 'Area / locality' : 'Area / community'}<input required maxLength={80}
              placeholder={isIndia ? 'e.g. Kothrud' : 'e.g. Al Barsha 2'} value={form.locality} onChange={set('locality')} /></label>
            <label>{isIndia ? 'City' : 'City / emirate'}<input required maxLength={80} autoComplete="address-level2"
              placeholder={isIndia ? 'e.g. Pune' : 'e.g. Dubai'} value={form.city} onChange={set('city')} /></label>
            {isIndia && <label>PIN code<input required inputMode="numeric" pattern="\d{6}" maxLength={6} autoComplete="postal-code" title="6 digits"
              value={form.pincode} onChange={set('pincode')} /></label>}
            <p className="muted">Caregivers see only your area and city until they accept a visit.</p>
          </fieldset>
          <label>Emergency contact (name & phone)<input value={form.emergencyContact} onChange={set('emergencyContact')} /></label>
        </>}
        {isCaregiver && <>
          <fieldset>
            <legend>Services I can provide</legend>
            {Object.entries(CATEGORY_LABEL).map(([key, label]) => (
              <label key={key} className="check"><input type="checkbox" checked={form.skills.includes(key)} onChange={() => toggleSkill(key)} /> {label}</label>
            ))}
          </fieldset>
          {/* CR-032: used only to match visits where the elder asked for women caregivers */}
          <fieldset>
            <legend>Gender</legend>
            {Object.entries(GENDERS).map(([value, label]) => (
              <label key={value} className="check"><input type="radio" name="gender" required value={value} checked={form.gender === value}
                onChange={() => setForm({ ...form, gender: value })} /> {label}</label>
            ))}
            <p className="muted">Some elders ask for women caregivers only. Only our team sees this.</p>
          </fieldset>
          <label>About you (experience, certifications)<textarea rows={3} value={form.bio} onChange={set('bio')} /></label>
          <p className="muted">Our team verifies every caregiver before they can accept jobs.</p>
        </>}
        <Alert>{error}</Alert>
        <button className="btn btn-xl btn-block" disabled={busy}>{busy ? 'Creating…' : 'Create account'}</button>
      </form>
      <p>Already registered? <Link to="/login">Log in</Link></p>
      </div>
    </div>
  )
}
