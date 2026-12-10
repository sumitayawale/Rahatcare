import { Navigate, Route, Routes } from 'react-router-dom'
import { useAuth } from './auth'
import Navbar from './components/Navbar'
import Home from './pages/Home'
import Login from './pages/Login'
import Register from './pages/Register'
import BookService from './pages/BookService'
import MyBookings from './pages/MyBookings'
import CaregiverDashboard from './pages/CaregiverDashboard'
import AdminDashboard from './pages/AdminDashboard'

function RequireRole({ role, children }) {
  const { user, loading } = useAuth()
  if (loading) return <p className="muted" role="status">Loading…</p>
  if (!user) return <Navigate to="/login" replace />
  if (role && user.role !== role) return <Navigate to="/" replace />
  return children
}

export default function App() {
  return (
    <>
      <Navbar />
      <main className="container">
        <Routes>
          <Route path="/" element={<Home />} />
          <Route path="/login" element={<Login />} />
          <Route path="/register" element={<Register />} />
          <Route path="/book" element={<RequireRole role="Elder"><BookService /></RequireRole>} />
          <Route path="/bookings" element={<RequireRole role="Elder"><MyBookings /></RequireRole>} />
          <Route path="/caregiver" element={<RequireRole role="Caregiver"><CaregiverDashboard /></RequireRole>} />
          <Route path="/admin" element={<RequireRole role="Admin"><AdminDashboard /></RequireRole>} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
      <footer className="footer">SahayCare · Care at home, with dignity</footer>
    </>
  )
}
