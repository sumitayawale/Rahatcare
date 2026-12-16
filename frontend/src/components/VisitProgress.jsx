import { useState } from 'react'
import { firstName, timeOnly } from '../api'
import { useAuth } from '../auth'
import ArrivalPhoto from './ArrivalPhoto'
import Icon from './Icon'

/**
 * CR-031: "✅ Anita arrived at 10:02 IST" / "Visit finished at 11:05 IST". The arrival selfie is offered to the managing
 * family member, admins and the elder themselves (Sumit's decisions); it is served by an authorised, never-cached endpoint.
 */
export default function VisitProgress({ b }) {
  const { user } = useAuth()
  const [showPhoto, setShowPhoto] = useState(false)
  if (!b.arrivedAt && !b.completedAt) return null
  const name = firstName(b.caregiverName) || 'The caregiver'
  const canSeePhoto = b.hasArrivalPhoto && ['Family', 'Admin', 'Elder'].includes(user.role)
  return (
    <div>
      {b.arrivedAt && <p className="arrived"><Icon name="checkCircle" size={22} /> {name} arrived at {timeOnly(b.arrivedAt, b.country)}</p>}
      {b.completedAt && <p className="arrived"><Icon name="checkCircle" size={22} /> Visit finished at {timeOnly(b.completedAt, b.country)}</p>}
      {canSeePhoto && !showPhoto && <button className="btn btn-ghost" onClick={() => setShowPhoto(true)}><Icon name="camera" />View arrival photo</button>}
      {canSeePhoto && showPhoto && <ArrivalPhoto bookingId={b.id} alt={`${name} on arrival`} />}
    </div>
  )
}
