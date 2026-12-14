import { BLOOD_GROUPS } from '../api'

/** CR-029: read-only Medical ID in a big, plain layout. Shows only what has been filled in. */
export default function MedicalIdView({ medical }) {
  if (!medical?.updatedAt) return <p className="muted">No Medical ID has been filled in yet.</p>
  const rows = [
    ['Allergies', medical.allergies],
    ['Conditions', medical.conditions],
    ['Medicines', medical.medicines],
    ['Doctor', [medical.doctorName, medical.doctorPhone].filter(Boolean).join(' · ')],
    ['Insurance', [medical.insuranceProvider, medical.insurancePolicyNumber && `policy ${medical.insurancePolicyNumber}`].filter(Boolean).join(' · ')],
    ['Other notes', medical.notes],
  ].filter(([, value]) => value)
  return (
    <div className="medical">
      <dl>
        <dt>Blood group</dt><dd className="blood">{BLOOD_GROUPS[medical.bloodGroup] ?? medical.bloodGroup}</dd>
        {rows.map(([label, value]) => <div key={label} style={{ display: 'contents' }}><dt>{label}</dt><dd>{value}</dd></div>)}
      </dl>
    </div>
  )
}
