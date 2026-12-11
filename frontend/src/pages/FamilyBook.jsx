import { useEffect, useState } from 'react'
import { useParams } from 'react-router-dom'
import { api } from '../api'
import Alert from '../components/Alert'
import BookService from './BookService'

/** CR-019: book a visit for a parent — loads the parent and this month's plan allowance first. */
export default function FamilyBook() {
  const { id } = useParams()
  const [summary, setSummary] = useState(null)
  const [error, setError] = useState('')
  useEffect(() => { api(`/family/elders/${id}/summary`).then(setSummary).catch(e => setError(e.message)) }, [id])
  if (error) return <Alert>{error}</Alert>
  if (!summary) return <p className="muted" role="status">Loading…</p>
  return <BookService key={id} elder={summary.elder} allowance={summary.allowance} plan={summary.plan} />
}
