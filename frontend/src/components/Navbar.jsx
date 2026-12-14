import { Link, NavLink, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth'

export default function Navbar() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  return (
    <header className="navbar">
      <Link to="/" className="brand">🤲 RahatCare</Link>
      <nav>
        {user?.role === 'Elder' && <>
          <NavLink to="/book">Book Help</NavLink>
          <NavLink to="/bookings">My Bookings</NavLink>
          <NavLink to="/safety">My safety</NavLink>
        </>}
        {user?.role === 'Family' && <>
          <NavLink to="/family" end>My parents</NavLink>
          <NavLink to="/bookings">Visits</NavLink>
        </>}
        {user?.role === 'Caregiver' && <NavLink to="/caregiver">My Jobs</NavLink>}
        {user?.role === 'Admin' && <NavLink to="/admin">Dashboard</NavLink>}
        {user
          ? <>
              <span className="muted">Hi, {user.fullName.split(' ')[0]}</span>
              <button className="btn btn-ghost" onClick={async () => { await logout(); navigate('/') }}>Log out</button>
            </>
          : <>
              <NavLink to="/login">Log in</NavLink>
              <Link to="/register" className="btn">Sign up</Link>
            </>}
      </nav>
    </header>
  )
}
