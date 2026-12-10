import { createContext, useContext, useState } from 'react'
import { api } from './api'

const AuthContext = createContext(null)

export function AuthProvider({ children }) {
  const [user, setUser] = useState(() => JSON.parse(localStorage.getItem('user') || 'null'))

  const save = ({ token, user }) => {
    localStorage.setItem('token', token)
    localStorage.setItem('user', JSON.stringify(user))
    setUser(user)
    return user
  }
  const login = async (email, password) => save(await api('/auth/login', { method: 'POST', body: { email, password } }))
  const register = async form => save(await api('/auth/register', { method: 'POST', body: form }))
  const logout = () => { localStorage.clear(); setUser(null) }

  return <AuthContext.Provider value={{ user, login, register, logout }}>{children}</AuthContext.Provider>
}

export const useAuth = () => useContext(AuthContext)

export const homeFor = role => ({ Elder: '/book', Caregiver: '/caregiver', Admin: '/admin' }[role] ?? '/')
