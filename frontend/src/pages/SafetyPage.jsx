import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api, BLOOD_GROUPS, firstName } from '../api'
import Alert from '../components/Alert'
import MedicalIdView from '../components/MedicalIdView'
import MedicineEditor from '../components/MedicineEditor'
import VisitPreferences from '../components/VisitPreferences'
import { IconTile } from '../components/Icon'
import PhoneField, { phoneForEditing } from '../components/PhoneField'
import EmergencyContactCard from '../components/EmergencyContactCard'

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
      setMedical(m); setForm({ ...Object.fromEntries(Object.keys(EMPTY).map(k => [k, m[k] ?? EMPTY[k]])), doctorPhone: phoneForEditing(m.doctorPhone, s.country) })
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
    try { setMedical(await api(`${base}/medical-id`, { method: 'PUT', body: form })); setEditing(false); setNotice('Health card saved.') }
    catch (err) { setError(err.message) }
  }

  if (!status) return <Alert>{error}</Alert>
  const who = id ? firstName(status.elderName) : 'you'
  return (
    <>
      <div className="page-head">
        <h1>{id ? `${status.elderName} — health and safety` : 'My health'}</h1>
        {id && <Link to="/family" className="btn btn-ghost">Back to my parents</Link>}
      </div>
      {notice && <Alert type="success">{notice}</Alert>}
      <Alert>{error}</Alert>

      <form className="card form" onSubmit={saveSettings}>
        <div className="card-head"><IconTile name="checkCircle" tone="ok" /><h2>Daily “I'm OK”</h2></div>
        <p className="muted">Each day, {id ? `${who} taps “I'm OK” (or you do after a call, or the caregiver does on a visit)` : 'you tap “I\'m OK” on your home page'}.
          If nobody does by the time below, {id ? 'you and our team' : 'our team and your family'} will see it in the app.</p>
        <label className="toggle"><input type="checkbox" checked={settings.enabled}
          onChange={e => setSettings({ ...settings, enabled: e.target.checked })} /> Daily “I'm OK” is {settings.enabled ? 'on' : 'off'}</label>
        <label>Tap by this time ({status.zone}, {id ? `${who}'s` : 'your'} local time)
          <input type="time" required value={settings.deadline} onChange={e => setSettings({ ...settings, deadline: e.target.value })} /></label>
        <button className="btn btn-lg">Save</button>
      </form>

      {/* CR-038: structured emergency contact with the contact's consent */}
      <EmergencyContactCard elderId={id} country={status.country} elderName={firstName(status.elderName)} />

      {/* CR-030: structured medicines with times, used for the daily reminders */}
      <section className="card" style={{ marginTop: '1.5rem' }} aria-labelledby="medicines-title">
        <div className="card-head"><IconTile name="pill" tone="Physiotherapy" /><h2 id="medicines-title">Medicines and reminders</h2></div>
        <p className="muted">Each medicine shows on {id ? `${who}'s` : 'your'} home page at its time. If it is not marked as taken within 2 hours, it counts as missed.</p>
        <MedicineEditor base={`${base}/medicines`} zone={status.zone} />
      </section>

      <section className="card" style={{ marginTop: '1.5rem' }} aria-labelledby="medical-title">
        <div className="card-head"><IconTile name="heart" tone="sos" /><h2 id="medical-title">Health card</h2></div>
        <p className="muted">Only the caregiver of an accepted visit can see this, during the visit. Our team sees it in an emergency.</p>
        {!editing && <>
          <MedicalIdView medical={medical} />
          <button className="btn btn-lg" style={{ marginTop: '1rem' }} onClick={() => setEditing(true)}>Edit health card</button>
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
            <PhoneField label="Doctor's phone" kind="any" value={form.doctorPhone} onChange={doctorPhone => setForm({ ...form, doctorPhone })} country={status.country}
              hint={`A mobile or the clinic's landline, e.g. ${status.country === 'UAE' ? '04 123 4567' : '020 2553 1234'}.`} />
            <label>Health insurance company<input maxLength={100} value={form.insuranceProvider} onChange={set('insuranceProvider')} /></label>
            <label>Insurance policy number<input maxLength={50} value={form.insurancePolicyNumber} onChange={set('insurancePolicyNumber')} /></label>
            <label>Anything else in an emergency<textarea rows={2} maxLength={500} placeholder="e.g. hard of hearing, uses a pacemaker" value={form.notes} onChange={set('notes')} /></label>
            <div className="row">
              <button className="btn btn-lg">Save health card</button>
              {medical?.updatedAt && <button type="button" className="btn btn-lg btn-ghost" onClick={() => setEditing(false)}>Go back</button>}
            </div>
          </form>
        )}
      </section>
      {/* CR-032 */}
      <section className="card" style={{ marginTop: '1.5rem' }} aria-labelledby="prefs-title">
        <div className="card-head"><IconTile name="user" tone="accent" /><h2 id="prefs-title">Visit choices</h2></div>
        <VisitPreferences base={base} who={id ? who : 'you'} />
      </section>

    </>
  )
}
