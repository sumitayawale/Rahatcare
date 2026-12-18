import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { useAuth, homeFor } from '../auth'
import { CATEGORY_LABEL, COUNTRIES, GENDERS } from '../api'
import Alert from '../components/Alert'
import Icon, { IconTile } from '../components/Icon'
import { PasswordInput } from './Login'
import PhoneField from '../components/PhoneField'
import EmergencyContactFields, { EMPTY_CONTACT, contactBody } from '../components/EmergencyContactFields'
import { usePageMeta } from './public/usePublic'

const ROLES = [
  ['Elder', 'I need care', 'Book help at home for myself.', 'user', 'Nursing'],
  ['Family', "I'm arranging care for a parent", 'Book visits and follow your mother or father, even from abroad.', 'family', 'accent'],
  ['Caregiver', "I'm a caregiver", 'Offer bathing, nursing, physiotherapy or a helping hand.', 'hands', 'Bathing'],
]

export default function Register() {
  const { register, config } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [form, setForm] = useState({
    role: ['Caregiver', 'Family'].includes(params.get('role')) ? params.get('role') : 'Elder',
    country: 'India',
    fullName: '', email: '', phone: '', password: '', addressLine: '', locality: '', city: '', pincode: '', skills: [], bio: '', gender: '',
    contact: EMPTY_CONTACT, messagesConsent: false, // CR-038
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
    if (form.role === 'Elder' && !form.contact.relation) return setError('Please choose how your emergency contact is related to you.')
    setBusy(true); setError('')
    // CR-018: the UAE has no PIN codes, so none is sent for UAE addresses.
    const { contact, ...fields } = form
    const body = isFamily
      ? { ...fields, addressLine: '', locality: '', city: '', pincode: '' }
      : { ...fields, pincode: isIndia ? form.pincode : '' }
    body.gender = isCaregiver ? form.gender : null // CR-032: caregivers only
    body.emergencyContactDetails = form.role === 'Elder' ? contactBody(contact) : null // CR-038: required for elders
    body.messagesConsent = isFamily && form.messagesConsent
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
        {/* CR-038: stored in international form (+91 / +971 / any country with +) */}
        <PhoneField label="Your mobile number" required value={form.phone} onChange={phone => setForm({ ...form, phone })} country={form.country} autoComplete="tel" />
        <PasswordInput required minLength={8} pattern="(?=.*[A-Za-z])(?=.*\d).{8,}" aria-describedby="pw-hint" autoComplete="new-password"
          title="At least 8 characters, with a letter and a number" value={form.password} onChange={set('password')}
          hint="At least 8 characters, with at least one letter and one number." />
        {isFamily && <>
          <p className="muted">After signing up you can add your parent's details and their home address.</p>
          <label className="toggle consent"><input type="checkbox" checked={form.messagesConsent} onChange={e => setForm({ ...form, messagesConsent: e.target.checked })} />
            <span>{config?.consent?.familyMessages ?? "I agree that RahatCare may contact me about my parent's care."} <span className="hint">(optional)</span></span></label>
        </>}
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
          {/* CR-038 (decision 3): required for elders who sign up themselves, with the contact's consent */}
          <EmergencyContactFields value={form.contact} onChange={contact => setForm({ ...form, contact })} country={form.country} required consentRequired
            legend="Who should we call in an emergency?">
            <p className="muted" style={{ margin: 0 }}>We use this only if you press SOS or miss your daily “I'm OK”. Please ask them first.</p>
          </EmergencyContactFields>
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
