import { Link, Navigate } from 'react-router-dom'
import { useAuth, homeFor } from '../auth'

const FEATURES = [
  { icon: '🛁', title: 'Bathing', text: 'Safe, dignified bathing and hygiene support by trained caregivers.' },
  { icon: '🩺', title: 'Nursing', text: 'Registered nurses for vitals, medicines, injections and wound care.' },
  { icon: '🤝', title: 'Helping Hand', text: 'Companionship, errands, groceries and escorts to the doctor.' },
]

export default function Home() {
  const { user } = useAuth()
  if (user) return <Navigate to={homeFor(user.role)} replace />
  return (
    <>
      <section className="hero">
        <h1>Care for your loved ones, at home.</h1>
        <p className="lead">RahatCare: book verified caregivers for bathing, nursing and everyday help — all in one place. Now in India and the UAE.</p>
        <div className="row">
          <Link to="/register" className="btn btn-lg">Get started</Link>
          <Link to="/register?role=Family" className="btn btn-lg btn-ghost">Arranging care for a parent?</Link>
          <Link to="/register?role=Caregiver" className="btn btn-lg btn-ghost">Join as a caregiver</Link>
        </div>
      </section>
      <section className="grid3">
        {FEATURES.map(f => (
          <div key={f.title} className="card feature">
            <div className="icon">{f.icon}</div>
            <h3>{f.title}</h3>
            <p>{f.text}</p>
          </div>
        ))}
      </section>
      <section className="card how">
        <h2>How it works</h2>
        <ol>
          <li><b>Choose a service</b> and a time that suits you.</li>
          <li><b>A verified caregiver accepts</b> — you see their name and phone.</li>
          <li><b>Care is delivered at home</b>, then you rate the visit.</li>
        </ol>
        <p className="muted">One-tap <b>SOS</b> is always available for emergencies.</p>
      </section>
    </>
  )
}
