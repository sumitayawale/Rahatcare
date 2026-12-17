import { useEffect, useState } from 'react'
import { api } from '../api'
import { useAuth } from '../auth'
import { formatPhone } from '../phone'
import Alert from './Alert'
import Icon, { IconTile } from './Icon'
import EmergencyContactFields, { EMPTY_CONTACT, RELATION_WORD, contactBody } from './EmergencyContactFields'
import { phoneForEditing } from './PhoneField'
import { useSingleFlight } from './ui'

const confirmedOn = iso => new Date(iso.endsWith('Z') ? iso : iso + 'Z').toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' })

/**
 * CR-038: the emergency contact on "My health" — the elder's own (/emergency-contact) or a parent's, edited by the
 * family member who manages them (/family/elders/:id/emergency-contact). Shows whether the contact has agreed.
 */
export default function EmergencyContactCard({ elderId, country, elderName }) {
  const { user } = useAuth()
  const path = elderId ? `/family/elders/${elderId}/emergency-contact` : '/emergency-contact'
  const isFamily = !!elderId
  const [data, setData] = useState(null)
  const [editing, setEditing] = useState(false)
  const [useMe, setUseMe] = useState(false)
  const [contact, setContact] = useState(EMPTY_CONTACT)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const once = useSingleFlight()
  useEffect(() => { api(path).then(setData).catch(e => setError(e.message)) }, [path])

  const startEdit = () => {
    const d = data?.details
    setUseMe(isFamily && (!d || d.relation === 'Family'))
    setContact(d && d.relation !== 'Family' ? { name: d.name, relation: d.relation ?? '', phone: phoneForEditing(d.phone, country), consent: !!d.consentAt } : EMPTY_CONTACT)
    setEditing(true); setNotice(''); setError('')
  }
  const save = e => {
    e.preventDefault()
    if (!useMe && !contact.relation) return setError('Please choose how they are related.')
    return once('save', async () => {
      setError('')
      try {
        setData(await api(path, { method: 'PUT', body: useMe ? { name: '', relation: null, phone: '', consent: false } : contactBody(contact) }))
        setEditing(false); setNotice('Emergency contact saved.')
      } catch (err) { setError(err.message) }
    })
  }

  const d = data?.details
  return (
    <section className="card" style={{ marginTop: '1.5rem' }} aria-labelledby="ec-title">
      <div className="card-head"><IconTile name="family" tone="accent" /><h2 id="ec-title">Emergency contact</h2></div>
      <p className="muted" style={{ marginTop: 0 }}>Who we call if {isFamily ? `${elderName} presses` : 'you press'} SOS or {isFamily ? 'misses' : 'miss'} the daily “I'm OK”.</p>
      {notice && <Alert type="success">{notice}</Alert>}
      {!editing && data && (
        <div className="contact-summary">
          {d ? <>
            <p className="big">{d.name} <span className="muted">({RELATION_WORD[d.relation] ?? 'other'})</span></p>
            <p style={{ margin: 0 }}><a href={`tel:${d.phone}`}><Icon name="phone" size={20} /> {formatPhone(d.phone)}</a></p>
            {d.consentAt
              ? <span className="consent-state chip chip-ok"><Icon name="checkCircle" />Agreed — confirmed on {confirmedOn(d.consentAt)}</span>
              : <span className="consent-state chip chip-warn"><Icon name="clock" />Not confirmed yet — please ask them, then tick the box</span>}
          </> : <p className="big">{data.display || 'No emergency contact yet'}</p>}
          <button type="button" className="btn btn-lg btn-ghost" style={{ justifySelf: 'start' }} onClick={startEdit}><Icon name="edit" />Change</button>
        </div>
      )}
      {editing && (
        <form className="form" onSubmit={save}>
          {isFamily && <label className="toggle"><input type="checkbox" checked={useMe} onChange={e => setUseMe(e.target.checked)} />
            <span>Me — {user.fullName}, {formatPhone(user.phone)}</span></label>}
          {!useMe && <EmergencyContactFields value={contact} onChange={setContact} country={country} required legend={isFamily ? 'Someone else' : 'Emergency contact'} />}
          <div className="row">
            <button className="btn btn-lg">Save</button>
            <button type="button" className="btn btn-lg btn-ghost" onClick={() => { setEditing(false); setError('') }}>Go back</button>
          </div>
        </form>
      )}
      <Alert>{error}</Alert>
    </section>
  )
}
