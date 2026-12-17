import { formatPhone } from '../phone'
import { BLOOD_GROUPS, WITH_FOOD } from '../api'

/** CR-029: read-only Medical ID in a big, plain layout. Shows only what has been filled in. */
export default function MedicalIdView({ medical }) {
  const schedule = medical?.schedule ?? []
  // CR-030: the structured medicine list is shown next to the free-text "Medicines" (both kept, neither filled from the other).
  const scheduleRow = schedule.length > 0 && (
    <><dt>Medicine schedule</dt><dd>{schedule.map(m => `${m.name}${m.dose ? ` ${m.dose}` : ''} — ${m.times.join(', ')}${m.withFood !== 'Any' ? ` (${WITH_FOOD[m.withFood].toLowerCase()})` : ''}`).join('\n')}</dd></>
  )
  if (!medical?.updatedAt) {
    return schedule.length > 0
      ? <div className="medical"><dl>{scheduleRow}</dl><p className="muted">Nothing else has been filled in yet.</p></div>
      : <p className="muted">Nothing has been filled in yet.</p>
  }
  const rows = [
    ['Allergies', medical.allergies],
    ['Conditions', medical.conditions],
    ['Medicines', medical.medicines],
    ['Doctor', [medical.doctorName, formatPhone(medical.doctorPhone)].filter(Boolean).join(' · ')],
    ['Insurance', [medical.insuranceProvider, medical.insurancePolicyNumber && `policy ${medical.insurancePolicyNumber}`].filter(Boolean).join(' · ')],
    ['Other notes', medical.notes],
  ].filter(([, value]) => value)
  return (
    <div className="medical">
      <dl>
        <dt>Blood group</dt><dd className="blood">{BLOOD_GROUPS[medical.bloodGroup] ?? medical.bloodGroup}</dd>
        {rows.map(([label, value]) => <div key={label} style={{ display: 'contents' }}><dt>{label}</dt><dd>{value}</dd></div>)}
        {scheduleRow}
      </dl>
    </div>
  )
}
