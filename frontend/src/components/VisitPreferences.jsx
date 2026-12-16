import { useEffect, useState } from 'react'
import { api } from '../api'
import Alert from './Alert'
import Icon from './Icon'

/** CR-032: default "Women caregivers only" and the caregivers who visited before (names only; ❤️ = favourite). */
export default function VisitPreferences({ base, who }) {
  const [prefs, setPrefs] = useState(null)
  const [past, setPast] = useState([])
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  useEffect(() => {
    api(`${base}/preferences`).then(setPrefs).catch(e => setError(e.message))
    api(`${base}/caregivers/past`).then(setPast).catch(() => {})
  }, [base])
  const save = async womenCaregiversOnly => {
    setError(''); setNotice('')
    try { setPrefs(await api(`${base}/preferences`, { method: 'PUT', body: { womenCaregiversOnly } })); setNotice('Saved.') }
    catch (e) { setError(e.message) }
  }
  if (!prefs) return <Alert>{error}</Alert>
  return (
    <div>
      <label className="toggle"><input type="checkbox" checked={prefs.womenCaregiversOnly} onChange={e => save(e.target.checked)} />
        Women caregivers only (ticked on every new booking; can be changed per visit)</label>
      {notice && <Alert type="success">{notice}</Alert>}
      <Alert>{error}</Alert>
      <h3>Caregivers who visited {who} before</h3>
      {past.length === 0 ? <p className="muted">None yet. After a visit you can ask for the same caregiver again when booking.</p> : (
        <ul className="dose-list">{past.map(c => <li key={c.caregiverId}><span>{c.favourite && <><Icon name="heartFilled" size={22} /> </>}{c.name}{c.favourite && <span className="sr-only"> (favourite)</span>}</span></li>)}</ul>
      )}
      <p className="muted">Mark a favourite with the heart button on a completed visit in your visits.</p>
    </div>
  )
}
