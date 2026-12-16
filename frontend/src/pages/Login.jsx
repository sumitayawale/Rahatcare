import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useAuth, homeFor } from '../auth'
import Alert from '../components/Alert'

// CR-018: demo users in Pune (India) and Dubai (UAE). No one-tap admin: the demo admin's password is a server secret.
const DEMO = [
  ['🇮🇳 Elder (Pune)', 'elder@rahatcare.demo'],
  ['🇮🇳 Caregiver (Pune)', 'caregiver@rahatcare.demo'],
  ['🇦🇪 Elder (Dubai)', 'elder.dubai@rahatcare.demo'],
  ['🇦🇪 Caregiver (Dubai)', 'caregiver.dubai@rahatcare.demo'],
  ['🇮🇳 Physiotherapist (Pune)', 'physio@rahatcare.demo'], // CR-033
  ['🇦🇪 Family in Dubai, mother in Pune', 'family.dubai@rahatcare.demo'], // CR-019
]

export default function Login() {
  const { login, demoMode } = useAuth()
  const navigate = useNavigate()
  const [form, setForm] = useState({ email: '', password: '' })
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  const submit = async e => {
    e.preventDefault()
    setBusy(true); setError('')
    try { navigate(homeFor((await login(form.email, form.password)).role)) }
    catch (err) { setError(err.message) }
    finally { setBusy(false) }
  }

  return (
    <div className="card narrow">
      <h1>Log in</h1>
      <form onSubmit={submit} className="form">
        <label>Email<input type="email" required value={form.email} onChange={e => setForm({ ...form, email: e.target.value })} /></label>
        <label>Password<input type="password" required value={form.password} onChange={e => setForm({ ...form, password: e.target.value })} /></label>
        <Alert>{error}</Alert>
        <button className="btn btn-lg" disabled={busy}>{busy ? 'Logging in…' : 'Log in'}</button>
      </form>
      <p>New here? <Link to="/register">Create an account</Link></p>
      {/* CR-020: shown when the server runs in demo mode (Demo:Enabled), so a hosted demo can show them too. */}
      {demoMode && (
        <div className="demo-box">
          <b>Demo accounts</b> (password <code>Demo@123</code>)
          <div className="row">
            {DEMO.map(([label, email]) => (
              <button key={email} type="button" className="btn btn-ghost btn-sm" onClick={() => setForm({ email, password: 'Demo@123' })}>{label}</button>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
