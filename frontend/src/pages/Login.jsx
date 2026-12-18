import { useId, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useAuth, homeFor } from '../auth'
import Alert from '../components/Alert'
import Icon from '../components/Icon'
import CareIllustration from '../components/Illustration'
import { usePageMeta } from './public/usePublic'

// CR-018: demo users in Pune (India) and Dubai (UAE). No one-tap admin: the demo admin's password is a server secret.
const DEMO = [
  ['Elder in Pune', 'elder@rahatcare.demo', 'user'],
  ['Family in Dubai, mother in Pune', 'family.dubai@rahatcare.demo', 'family'], // CR-019
  ['Elder in Dubai', 'elder.dubai@rahatcare.demo', 'user'],
  ['Caregiver in Pune', 'caregiver@rahatcare.demo', 'hands'],
  ['Caregiver in Dubai', 'caregiver.dubai@rahatcare.demo', 'hands'],
  ['Physiotherapist in Pune', 'physio@rahatcare.demo', 'physio'], // CR-033
]

/** A password field with a large "Show" / "Hide" button. */
export function PasswordInput({ label = 'Password', hint, ...props }) {
  const [show, setShow] = useState(false)
  const id = useId()
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <span className="password-field">
        <input id={id} type={show ? 'text' : 'password'} {...props} />
        <button type="button" className="btn btn-quiet" onClick={() => setShow(s => !s)} aria-pressed={show} aria-controls={id}>
          <Icon name={show ? 'eyeOff' : 'eye'} />{show ? 'Hide' : 'Show'}<span className="sr-only"> password</span></button>
      </span>
      {hint && <span className="hint" id={props['aria-describedby']}>{hint}</span>}
    </div>
  )
}

export default function Login() {
  const { login, demoMode } = useAuth()
  const navigate = useNavigate()
  const [form, setForm] = useState({ email: '', password: '' })
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  usePageMeta('RahatCare — Log in', 'Log in to RahatCare to book help, see your visits and stay in touch with your family.')

  const submit = async e => {
    e.preventDefault()
    setBusy(true); setError('')
    try { navigate(homeFor((await login(form.email, form.password)).role)) }
    catch (err) { setError(err.message) }
    finally { setBusy(false) }
  }

  return (
    <div className="pub-auth pub-auth-split">
     <div className="auth-wrap">
      <div className="card">
        <h1>Welcome back</h1>
        <p className="muted">Log in to book help, see your visits and stay in touch with your family.</p>
        <form onSubmit={submit} className="form">
          <label className="field">Email<input type="email" required autoComplete="email" value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} /></label>
          <PasswordInput required autoComplete="current-password" value={form.password} onChange={e => setForm({ ...form, password: e.target.value })} />
          <Alert>{error}</Alert>
          <button className="btn btn-xl btn-block" disabled={busy}>{busy ? 'Logging in…' : 'Log in'}</button>
        </form>
        <p>New here? <Link to="/register">Create an account</Link></p>
      </div>
      {/* CR-020: shown when the server runs in demo mode (Demo:Enabled), so a hosted demo can show them too. */}
      {demoMode && (
        <section className="demo-box" aria-labelledby="demo-title">
          <h2 id="demo-title" style={{ margin: 0, fontSize: 'var(--fs-lg)' }}>Demo accounts</h2>
          <p className="small" style={{ margin: 0 }}>Tap one to fill in the form (password <code>Demo@123</code>), then press Log in.</p>
          <div className="demo-accounts">
            {DEMO.map(([label, email, icon]) => (
              <button key={email} type="button" className="btn btn-ghost" onClick={() => setForm({ email, password: 'Demo@123' })}><Icon name={icon} />{label}</button>
            ))}
          </div>
        </section>
      )}
     </div>
     <div className="pub-auth-art" aria-hidden="true"><CareIllustration /></div>
    </div>
  )
}
