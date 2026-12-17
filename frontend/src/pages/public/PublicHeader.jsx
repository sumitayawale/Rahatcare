import { useEffect, useRef, useState } from 'react'
import { Link, NavLink, useLocation } from 'react-router-dom'
import Logo from '../../components/Logo'
import Icon from '../../components/Icon'
import { DisplayControls, HeaderMenu } from '../../components/Navbar'

export const PUBLIC_LINKS = [['/', 'Home', true], ['/services', 'Services', false], ['/families', 'For families', false]]

/** The phone menu: an accessible sheet (focus is trapped inside, Esc closes it, big targets). */
function MenuSheet({ onClose }) {
  const ref = useRef(null)
  useEffect(() => {
    const node = ref.current
    const items = () => [...node.querySelectorAll('button, [href], input, select, textarea')].filter(el => !el.disabled && el.offsetParent !== null)
    items()[0]?.focus()
    const onKey = e => {
      if (e.key === 'Escape') { e.preventDefault(); onClose() }
      if (e.key !== 'Tab') return
      const list = items(), first = list[0], last = list[list.length - 1]
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus() }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus() }
    }
    node.addEventListener('keydown', onKey)
    document.body.style.overflow = 'hidden'
    return () => { node.removeEventListener('keydown', onKey); document.body.style.overflow = '' }
  }, [onClose])
  return (
    <div className="pub-sheet-backdrop" onMouseDown={e => { if (e.target === e.currentTarget) onClose() }}>
      <div className="pub-sheet" role="dialog" aria-modal="true" aria-label="Menu" ref={ref}>
        <div className="pub-sheet-head">
          <span className="pub-sheet-title">Menu</span>
          <button type="button" className="btn btn-quiet pub-btn" onClick={onClose}><Icon name="close" />Close<span className="sr-only"> menu</span></button>
        </div>
        <nav aria-label="Pages" className="pub-sheet-nav">
          {PUBLIC_LINKS.map(([to, label, end]) => <NavLink key={to} to={to} end={end} onClick={onClose}>{label}<Icon name="arrowRight" size={20} /></NavLink>)}
        </nav>
        <div className="pub-sheet-actions">
          <Link to="/register" className="btn pub-btn pub-btn-lg" onClick={onClose}>Sign up</Link>
          <Link to="/login" className="btn btn-ghost pub-btn pub-btn-lg" onClick={onClose}>Log in</Link>
        </div>
        <div className="pub-sheet-prefs"><DisplayControls /></div>
      </div>
    </div>
  )
}

/** CR-039: the public header — logo, three pages, Log in / Sign up and the text-size menu. Sticky, with a soft blur. */
export default function PublicHeader() {
  const [open, setOpen] = useState(false)
  const btn = useRef(null)
  const header = useRef(null)
  const { pathname } = useLocation()
  const close = () => { setOpen(false); btn.current?.focus() }
  useEffect(() => { setOpen(false) }, [pathname])
  useEffect(() => {
    const node = header.current
    if (!node || typeof ResizeObserver === 'undefined') return
    const ro = new ResizeObserver(() => document.documentElement.style.setProperty('--topbar-h', `${node.offsetHeight}px`))
    ro.observe(node)
    return () => ro.disconnect()
  }, [])
  return (
    <>
      <a href="#main" className="skip-link">Skip to main content</a>
      <header className="pub pub-header" ref={header}>
        <div className="pub-header-inner">
          <Link to="/" className="brand" aria-label="RahatCare home"><Logo /></Link>
          <nav className="pub-nav pub-desk" aria-label="Main">
            {PUBLIC_LINKS.map(([to, label, end]) => <NavLink key={to} to={to} end={end}>{label}</NavLink>)}
          </nav>
          <div className="pub-actions pub-desk">
            <NavLink to="/login" className="btn btn-quiet pub-btn">Log in</NavLink>
            <Link to="/register" className="btn pub-btn">Sign up</Link>
            <HeaderMenu />
          </div>
          <div className="pub-actions pub-mob">
            <NavLink to="/login" className="btn btn-quiet pub-btn">Log in</NavLink>
            <button type="button" className="btn btn-ghost pub-btn" ref={btn} aria-haspopup="dialog" aria-expanded={open} onClick={() => setOpen(true)}>
              <Icon name="menu" />Menu</button>
          </div>
        </div>
      </header>
      {open && <MenuSheet onClose={close} />}
    </>
  )
}
