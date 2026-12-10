const LABEL = { Requested: 'Finding caregiver', Accepted: 'Caregiver assigned', InProgress: 'In progress', Completed: 'Completed', Cancelled: 'Cancelled' }
export default function StatusBadge({ status }) {
  return <span className={`badge badge-${status}`}>{LABEL[status] ?? status}</span>
}
