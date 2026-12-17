import { Link } from 'react-router-dom'
import Logo from '../../components/Logo'

/** CR-039: the public footer. Only pages that exist; no invented contact details. */
export default function PublicFooter() {
  return (
    <footer className="pub pub-footer">
      <div className="pub-wrap pub-footer-grid">
        <div className="pub-footer-brand">
          <Link to="/" className="brand" aria-label="RahatCare home"><Logo /></Link>
          <p>Care at home, with dignity.</p>
          <p className="pub-footer-note">Verified caregivers for elders in India and the UAE, and for the families who love them.</p>
        </div>
        <nav aria-labelledby="pf-explore">
          <h2 id="pf-explore">Explore</h2>
          <ul><li><Link to="/">Home</Link></li><li><Link to="/services">Services and prices</Link></li><li><Link to="/families">For families abroad</Link></li></ul>
        </nav>
        <nav aria-labelledby="pf-join">
          <h2 id="pf-join">Join</h2>
          <ul><li><Link to="/register">Sign up</Link></li><li><Link to="/register?role=Caregiver">Join as a caregiver</Link></li><li><Link to="/login">Log in</Link></li></ul>
        </nav>
        <div>
          <h2>India &amp; UAE</h2>
          <p className="pub-footer-note">Care visits in India and the UAE. Prices in rupees (₹) and dirhams (AED).</p>
        </div>
      </div>
      <div className="pub-wrap pub-footer-base">© {new Date().getFullYear()} RahatCare</div>
    </footer>
  )
}
