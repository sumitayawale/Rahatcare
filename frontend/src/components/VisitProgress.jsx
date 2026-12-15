import { useState } from 'react'
import { firstName, timeOnly } from '../api'
import { useAuth } from '../auth'

/**
 * CR-031: "✅ Anita arrived at 10:02 IST" / "Visit finished at 11:05 IST". The arrival selfie is offered only to the
 * managing family member and admins (Sumit's decision 6); it is served by an authorised, never-cached endpoint.
 */
export default function VisitProgress({ b }) {
  const { user } = useAuth()
  const [showPhoto, setShowPhoto] = useState(false)
  if (!b.arrivedAt && !b.completedAt) return null
  const name = firstName(b.caregiverName) || 'The caregiver'
  const canSeePhoto = b.hasArrivalPhoto && (user.role === 'Family' || user.role === 'Admin')
  return (
    <div>
      {b.arrivedAt && <p className="arrived">✅ {name} arrived at {timeOnly(b.arrivedAt, b.country)}</p>}
      {b.completedAt && <p className="arrived">✅ Visit finished at {timeOnly(b.completedAt, b.country)}</p>}
      {canSeePhoto && !showPhoto && <button className="btn btn-ghost" onClick={() => setShowPhoto(true)}>View arrival photo</button>}
      {canSeePhoto && showPhoto && <img src={`/api/bookings/${b.id}/arrival-photo`} alt={`${name} on arrival`} className="arrival-photo" />}
    </div>
  )
}
