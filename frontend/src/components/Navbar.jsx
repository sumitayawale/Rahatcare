import { useEffect, useRef, useState } from 'react'
import { Link, NavLink, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth'
import { TEXT_SIZES, usePrefs } from '../prefs'
import Logo from './Logo'
import Icon from './Icon'
import { Avatar } from './ui'
import { useSos } from './SosButton'
import { useCallMe } from './SupportBox'

/**
 * Nav items per role. Elders and families get a bottom tab bar on phones; caregivers/admins keep the top bar (phase 2).
 * Elder phone bar: Home · Book · [Help — raised red centre button] · My visits · My health. URLs are unchanged.
 */
const NAV = {
  Elder: [['/elder', 'Home', 'home'], ['/book', 'Book', 'calendar'], ['/bookings', 'My visits', 'clock'], ['/safety', 'My health', 'heart']],
  Family: [['/family', 'My parents', 'family'], ['/bookings', 'Visits', 'clock']],
  Caregiver: [['/caregiver', 'My jobs', 'hands']],
  Admin: [['/admin', 'Dashboard', 'home']],
}

function DisplayControls() {
  const { prefs, setPrefs } = usePrefs()
  return (
    <>
      <div>
        <h2 id="textsize-label">Text size</h2>
        <div className="textsize" role="group" aria-labelledby="textsize-label">
          {TEXT_SIZES.map((t, i) => (
            <button key={t.label} type="button" aria-pressed={prefs.textSize === i} onClick={() => setPrefs({ ...prefs, textSize: i })}>
              {t.label}<span className="sr-only"> ({t.name})</span></button>
          ))}
        </div>
      </div>
      <label className="toggle"><input type="checkbox" checked={prefs.highContrast} onChange={e => setPrefs({ ...prefs, highContrast: e.target.checked })} />
        <Icon name="contrast" size={26} /> High contrast</label>
    </>
  )
}

/** The menu behind the person/"Text size" button: name, text size, high contrast, log out. Esc or a click outside closes it. */
function HeaderMenu() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [open, setOpen] = useState(false)
  const wrap = useRef(null)
  useEffect(() => {
    if (!open) return
    const onDown = e => { if (!wrap.current?.contains(e.target)) setOpen(false) }
    const onKey = e => { if (e.key === 'Escape') { setOpen(false); wrap.current?.querySelector('button')?.focus() } }
    document.addEventListener('mousedown', onDown)
    document.addEventListener('keydown', onKey)
    return () => { document.removeEventListener('mousedown', onDown); document.removeEventListener('keydown', onKey) }
  }, [open])
  return (
    <div className="menu-wrap" ref={wrap}>
      <button type="button" className="btn btn-ghost icon-btn" aria-expanded={open} aria-haspopup="true" aria-label={user ? undefined : 'Text size and contrast'} onClick={() => setOpen(o => !o)}>
        {user ? <><Avatar name={user.fullName} tone="teal" /><span className="sr-only">Menu for {user.fullName}: text size, contrast, log out</span></>
          : <><Icon name="textSize" size={26} /><span className="hide-sm">Text size</span></>}
      </button>
      {open && (
        <div className="menu" role="region" aria-label="Display settings and account">
          {user && <div className="menu-who"><Avatar name={user.fullName} tone="teal" /><div><b>{user.fullName}</b><div className="small muted">{user.email}</div></div></div>}
          <DisplayControls />
          {user && <button type="button" className="btn btn-lg btn-ghost" onClick={async () => { setOpen(false); await logout(); navigate('/') }}>
            <Icon name="logout" />Log out</button>}
        </div>
      )}
    </div>
  )
}

export default function Navbar() {
  const { user } = useAuth()
  const { setRole } = usePrefs()
  useEffect(() => { if (user) setRole(user.role) }, [user, setRole])
  const items = NAV[user?.role] ?? []
  const sos = useSos()
  const callMe = useCallMe()
  const withBottom = user?.role === 'Elder' || user?.role === 'Family'
  useEffect(() => { document.documentElement.classList.toggle('has-bottomnav', withBottom) }, [withBottom])
  return (
    <>
      <a href="#main" className="skip-link">Skip to main content</a>
      <header className={user ? 'topbar' : 'topbar logged-out'}>
        <div className="topbar-inner">
          <Link to="/" className="brand" aria-label="RahatCare home"><Logo /></Link>
          {user && <nav className="topnav" aria-label="Main">
            {items.map(([to, label, icon]) => <NavLink key={to} to={to} end={to === '/family'}><Icon name={icon} size={24} />{label}</NavLink>)}
            {user?.role === 'Elder' && <a href="#help" className="nav-sos" onClick={e => { e.preventDefault(); sos.send() }}><Icon name="sos" size={24} />Help</a>}
            {user?.role === 'Family' && <a href="#call" onClick={e => { e.preventDefault(); callMe.open() }}><Icon name="phone" size={24} />Call us</a>}
          </nav>}
          <div className="topbar-actions">
            {!user && <><NavLink to="/login" className="btn btn-quiet">Log in</NavLink><Link to="/register" className="btn">Sign up</Link></>}
            <HeaderMenu />
          </div>
        </div>
      </header>
      {withBottom && (
        <nav className={`bottomnav${user.role === 'Elder' ? ' bottomnav-elder' : ''}`} aria-label="Main (bottom)">
          {user.role === 'Elder' ? <>
            {items.slice(0, 2).map(([to, label, icon]) => <NavLink key={to} to={to}><Icon name={icon} />{label}</NavLink>)}
            <button type="button" className="nav-help" onClick={sos.send}><span className="nav-help-disc"><Icon name="sos" /></span>Help</button>
            {items.slice(2).map(([to, label, icon]) => <NavLink key={to} to={to}><Icon name={icon} />{label}</NavLink>)}
          </> : <>
            {items.map(([to, label, icon]) => <NavLink key={to} to={to} end={to === '/family'}><Icon name={icon} />{label}</NavLink>)}
            <button type="button" onClick={callMe.open}><Icon name="phone" />Call us</button>
          </>}
        </nav>
      )}
      {sos.dialog}
      {callMe.dialog}
    </>
  )
}
