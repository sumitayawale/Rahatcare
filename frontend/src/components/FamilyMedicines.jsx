import { useCallback, useEffect, useState } from 'react'
import { api } from '../api'
import MedicineToday from './MedicineToday'

/** CR-030: a parent's medicines on the "My parents" card — adherence, and due/missed doses with "<Name> took it". */
export default function FamilyMedicines({ elder, onChange }) {
  const [a, setA] = useState(null)
  const base = `/family/elders/${elder.id}/medicines`
  const load = useCallback(() => api(`${base}/adherence`).then(setA).catch(() => setA(null)), [base])
  const changed = () => { load(); onChange?.() }
  useEffect(() => { load() }, [load])
  if (!a || (a.weekDue === 0 && a.todayDue === 0)) return <MedicineToday base={base} mode="family" compact onChange={changed} />
  return (
    <div className="medicines">
      <p>Medicines: today {a.todayTaken} of {a.todayDue} taken · last 7 days <b>{a.weekTaken} of {a.weekDue}</b> taken</p>
      <MedicineToday base={base} mode="family" compact onChange={changed} />
    </div>
  )
}
