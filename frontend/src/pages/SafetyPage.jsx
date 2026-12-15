import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api, BLOOD_GROUPS, firstName } from '../api'
import Alert from '../components/Alert'
import MedicalIdView from '../components/MedicalIdView'
import MedicineEditor from '../components/MedicineEditor'
import VisitPreferences from '../components/VisitPreferences'

const EMPTY = { bloodGroup: 'Unknown', allergies: '', conditions: '', medicines: '', doctorName: '', doctorPhone: '',
  insuranceProvider: '', insurancePolicyNumber: '', notes: '' }

/**
 * CR-027 check-in settings + CR-029 Medical ID. The elder edits their own (/safety); a family member edits a parent
 * they manage (/family/elders/:id/safety). Health data stays in the page and the API body — never in the URL.
 */
export default function SafetyPage() {
  const { id } = useParams() // set = family member editing a parent
  const base = id ? `/family/elders/${id}` : ''
  const [status, setStatus] = useState(null)
  const [settings, setSettings] = useState({ enabled: false, deadline: '11:00' })
  const [medical, setMedical] = useState(null)
  const [form, setForm] = useState(EMPTY)
  const [editing, setEditing] = useState(false)
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  const set = key => e => setForm({ ...form, [key]: e.target.value })

  useEffect(() => {
    Promise.all([api(`${base}/checkin`), api(`${base}/medical-id`)]).then(([s, m]) => {
      setStatus(s); setSettings({ enabled: s.enabled, deadline: s.deadline })
      setMedical(m); setForm(Object.fromEntries(Object.keys(EMPTY).map(k => [k, m[k] ?? EMPTY[k]])))
      setEditing(!m.updatedAt)
    }).catch(e => setError(e.message))
  }, [base])

  const saveSettings = async e => {
    e.preventDefault(); setError(''); setNotice('')
    try { const s = await api(`${base}/checkin/settings`, { method: 'PUT', body: settings }); setStatus(s); setNotice('Check-in settings saved.') }
    catch (err) { setError(err.message) }
  }
  const saveMedical = async e => {
    e.preventDefault(); setError(''); setNotice('')
    try { setMedical(await api(`${base}/medical-id`, { method: 'PUT', body: form })); setEditing(false); setNotice('Medical ID saved.') }
    catch (err) { setError(err.message) }
  }

  if (!status) return <Alert>{error}</Alert>
  const who = id ? firstName(status.elderName) : 'you'
  return (
    <>
      <div className="page-head">
        <h1>{id ? `${status.elderName} — safety` : 'My safety'}</h1>
        {id && <Link to="/family" className="btn btn-ghost">← My parents</Link>}
      </div>
      {notice && <Alert type="success">{notice}</Alert>}
      <Alert>{error}</Alert>

      <form className="card form" onSubmit={saveSettings}>
        <h2 style={{ marginTop: 0 }}>Daily “I'm OK” check-in</h2>
        <p className="muted">Each day {id ? `${who} (or you, after a call, or the caregiver on a visit) taps` : 'you tap'} “I'm OK”.
          If nobody does by the time below, {id ? 'you and our team are' : 'our team and your family are'} alerted.</p>
        <label className="toggle"><input type="checkbox" checked={settings.enabled}
          onChange={e => setSettings({ ...settings, enabled: e.target.checked })} /> Daily check-in is {settings.enabled ? 'on' : 'off'}</label>
        <label>Check in by ({status.zone}, {id ? `${who}'s` : 'your'} local time)
          <input type="time" required value={settings.deadline} onChange={e => setSettings({ ...settings, deadline: e.target.value })} /></label>
        <button className="btn btn-lg">Save check-in settings</button>
      </form>

      {/* CR-032 */}
      <section className="card" style={{ marginTop: '1.5rem' }} aria-labelledby="prefs-title">
        <h2 id="prefs-title" style={{ marginTop: 0 }}>Visit preferences</h2>
        <VisitPreferences base={base} who={id ? who : 'you'} />
      </section>

      {/* CR-030: structured medicines with times, used for the daily reminders */}
      <section className="card" style={{ marginTop: '1.5rem' }} aria-labelledby="medicines-title">
        <h2 id="medicines-title" style={{ marginTop: 0 }}>Medicines and reminders</h2>
        <p className="muted">Each medicine shows up at its time on {id ? `${who}'s` : 'your'} home page; a dose not marked within 2 hours counts as missed.</p>
        <MedicineEditor base={`${base}/medicines`} zone={status.zone} />
      </section>

      <section className="card" style={{ marginTop: '1.5rem' }} aria-labelledby="medical-title">
        <h2 id="medical-title" style={{ marginTop: 0 }}>Medical ID</h2>
        <p className="muted">Shown to the caregiver only during a visit they have accepted, and to our team in an emergency.</p>
        {!editing && <>
          <MedicalIdView medical={medical} />
          <button className="btn btn-lg" style={{ marginTop: '1rem' }} onClick={() => setEditing(true)}>Edit Medical ID</button>
        </>}
        {editing && (
          <form className="form" onSubmit={saveMedical}>
            <label>Blood group
              <select value={form.bloodGroup} onChange={set('bloodGroup')}>
                {Object.entries(BLOOD_GROUPS).map(([value, text]) => <option key={value} value={value}>{text}</option>)}
              </select></label>
            <label>Allergies<textarea rows={2} maxLength={500} placeholder="e.g. penicillin, peanuts" value={form.allergies} onChange={set('allergies')} /></label>
            <label>Health conditions<textarea rows={2} maxLength={500} placeholder="e.g. diabetes, high blood pressure" value={form.conditions} onChange={set('conditions')} /></label>
            <label>Current medicines (one per line)<textarea rows={4} maxLength={1000} placeholder="e.g. Metformin 500 mg — morning and night" value={form.medicines} onChange={set('medicines')} /></label>
            <label>Doctor's name<input maxLength={100} value={form.doctorName} onChange={set('doctorName')} /></label>
            <label>Doctor's phone<input type="tel" maxLength={30} value={form.doctorPhone} onChange={set('doctorPhone')} /></label>
            <label>Health insurance company<input maxLength={100} value={form.insuranceProvider} onChange={set('insuranceProvider')} /></label>
            <label>Insurance policy number<input maxLength={50} value={form.insurancePolicyNumber} onChange={set('insurancePolicyNumber')} /></label>
            <label>Anything else in an emergency<textarea rows={2} maxLength={500} placeholder="e.g. hard of hearing, uses a pacemaker" value={form.notes} onChange={set('notes')} /></label>
            <div className="row">
              <button className="btn btn-lg">Save Medical ID</button>
              {medical?.updatedAt && <button type="button" className="btn btn-lg btn-ghost" onClick={() => setEditing(false)}>Go back</button>}
            </div>
          </form>
        )}
      </section>
    </>
  )
}
