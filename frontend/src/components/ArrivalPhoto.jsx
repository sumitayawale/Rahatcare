import { useEffect, useState } from 'react'
import { apiBlob } from '../api'
import Alert from './Alert'

/** Batch B review: loads the selfie through apiBlob (base URL + login renewal) and shows it from an object URL. */
export default function ArrivalPhoto({ bookingId, alt }) {
  const [url, setUrl] = useState(null)
  const [error, setError] = useState('')
  useEffect(() => {
    let objectUrl = null
    let cancelled = false
    apiBlob(`/bookings/${bookingId}/arrival-photo`)
      .then(blob => { if (!cancelled) { objectUrl = URL.createObjectURL(blob); setUrl(objectUrl) } })
      .catch(e => { if (!cancelled) setError(e.message) })
    return () => { cancelled = true; if (objectUrl) URL.revokeObjectURL(objectUrl) }
  }, [bookingId])
  if (error) return <Alert>{error}</Alert>
  return url ? <img src={url} alt={alt} className="arrival-photo" /> : <p className="muted">Loading photo…</p>
}
