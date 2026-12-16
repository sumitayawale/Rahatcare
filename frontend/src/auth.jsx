import { createContext, useCallback, useContext, useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, setSessionExpiredHandler } from './api'

const AuthContext = createContext(null)

// CR-009: no token or user data is kept in localStorage (CR-015 keeps only a "renewed at" timestamp there). On startup we ask the server who is logged in
// (the httpOnly cookie decides) and show a loading state until we know.
export function AuthProvider({ children }) {
  const navigate = useNavigate()
  const [user, setUser] = useState(null)
  const [loading, setLoading] = useState(true)
  const [demoMode, setDemoMode] = useState(false)
  const [config, setConfig] = useState({ callbackPromise: '', whatsApp: {} }) // CR-028 support settings

  useEffect(() => {
    localStorage.removeItem('token') // clean up what older versions of the app stored
    localStorage.removeItem('user')
    api('/config').then(c => { setDemoMode(!!c?.demoMode); setConfig({ callbackPromise: c?.callbackPromise ?? '', whatsApp: c?.whatsApp ?? {} }) })
      .catch(() => setDemoMode(false)) // CR-020
    api('/auth/me', { quiet401: true }).then(setUser).catch(() => setUser(null)).finally(() => setLoading(false))
  }, [])

  useEffect(() => {
    setSessionExpiredHandler(() => { setUser(null); navigate('/login', { replace: true }) })
  }, [navigate])

  const login = async (email, password) => {
    const u = await api('/auth/login', { method: 'POST', body: { email, password } })
    setUser(u)
    return u
  }
  const register = async form => {
    const u = await api('/auth/register', { method: 'POST', body: form })
    setUser(u)
    return u
  }
  const logout = useCallback(async () => {
    try { await api('/auth/logout', { method: 'POST' }) } catch { /* cookies are cleared server-side when possible */ }
    setUser(null)
  }, [])

  return <AuthContext.Provider value={{ user, loading, demoMode, config, login, register, logout }}>{children}</AuthContext.Provider>
}

export const useAuth = () => useContext(AuthContext)

export const homeFor = role => ({ Elder: '/elder', Caregiver: '/caregiver', Admin: '/admin', Family: '/family' }[role] ?? '/')
