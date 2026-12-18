import { Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { useAuth } from './auth'
import Navbar from './components/Navbar'
import Home from './pages/public/Home'
import Services from './pages/public/Services'
import Families from './pages/public/Families'
import PublicHeader from './pages/public/PublicHeader'
import PublicFooter from './pages/public/PublicFooter'
import { ScrollToTop } from './pages/public/usePublic'
import Login from './pages/Login'
import Register from './pages/Register'
import BookService from './pages/BookService'
import MyBookings from './pages/MyBookings'
import CaregiverDashboard from './pages/CaregiverDashboard'
import AdminDashboard from './pages/AdminDashboard'
import FamilyHome from './pages/FamilyHome'
import ElderForm from './pages/ElderForm'
import FamilyBook from './pages/FamilyBook'
import ElderSummary from './pages/ElderSummary'
import SafetyPage from './pages/SafetyPage'
import ElderHome from './pages/ElderHome'
import { Loading } from './components/ui'

/** CR-020: hosted demos hold demo data only. */
function DemoBanner() {
  const { demoMode } = useAuth()
  if (!demoMode) return null
  return <aside className="demo-banner" aria-label="Demo notice">Demo version — please don't enter real personal or health details.</aside>
}

function RequireRole({ role, children }) {
  // role: one role name, or a list of allowed roles
  const { user, loading } = useAuth()
  if (loading) return <Loading />
  if (!user) return <Navigate to="/login" replace />
  if (role && ![role].flat().includes(user.role)) return <Navigate to="/" replace />
  return children
}

/** CR-039: the public front of the site (logged-out visitors) shares one header and footer. */
const PUBLIC_PATHS = ['/', '/services', '/families', '/login', '/register']

export default function App() {
  const { user } = useAuth()
  const { pathname } = useLocation()
  const isPublic = PUBLIC_PATHS.includes(pathname)
  const publicChrome = isPublic && !user
  return (
    <>
      {isPublic && <ScrollToTop />}
      {publicChrome ? <PublicHeader /> : <Navbar />}
      <DemoBanner />
      <main className={isPublic ? 'pub pub-main' : 'container'} id="main" tabIndex={-1}>
        <Routes>
          <Route path="/" element={<Home />} />
          <Route path="/services" element={<Services />} />
          <Route path="/families" element={<Families />} />
          <Route path="/login" element={<Login />} />
          <Route path="/register" element={<Register />} />
          <Route path="/elder" element={<RequireRole role="Elder"><ElderHome /></RequireRole>} />
          <Route path="/book" element={<RequireRole role="Elder"><BookService /></RequireRole>} />
          <Route path="/bookings" element={<RequireRole role={['Elder', 'Family']}><MyBookings /></RequireRole>} />
          {/* CR-019: family members arranging care for parents */}
          <Route path="/family" element={<RequireRole role="Family"><FamilyHome /></RequireRole>} />
          <Route path="/family/elders/new" element={<RequireRole role="Family"><ElderForm key="new" /></RequireRole>} />
          <Route path="/family/elders/:id/edit" element={<RequireRole role="Family"><ElderForm key="edit" /></RequireRole>} />
          <Route path="/family/elders/:id/book" element={<RequireRole role="Family"><FamilyBook /></RequireRole>} />
          <Route path="/family/elders/:id/summary" element={<RequireRole role="Family"><ElderSummary /></RequireRole>} />
          {/* CR-027 / CR-029 */}
          <Route path="/safety" element={<RequireRole role="Elder"><SafetyPage key="self" /></RequireRole>} />
          <Route path="/family/elders/:id/safety" element={<RequireRole role="Family"><SafetyPage key="family" /></RequireRole>} />
          <Route path="/caregiver" element={<RequireRole role="Caregiver"><CaregiverDashboard key="today" /></RequireRole>} />
          <Route path="/caregiver/open" element={<RequireRole role="Caregiver"><CaregiverDashboard key="open" section="open" /></RequireRole>} />
          <Route path="/caregiver/earnings" element={<RequireRole role="Caregiver"><CaregiverDashboard key="earnings" section="earnings" /></RequireRole>} />
          <Route path="/admin" element={<RequireRole role="Admin"><AdminDashboard /></RequireRole>} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
      {publicChrome ? <PublicFooter /> : <footer className="footer">RahatCare · Care at home, with dignity · India &amp; UAE</footer>}
    </>
  )
}
