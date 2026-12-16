import Icon from './Icon'

/** Status chip with an icon and words (never colour alone). */
const STATUS = {
  Requested: ['Finding a caregiver', 'clock'],
  Accepted: ['Caregiver assigned', 'user'],
  InProgress: ['Visit in progress', 'hands'],
  Completed: ['Completed', 'checkCircle'],
  Cancelled: ['Cancelled', 'close'],
}
export default function StatusBadge({ status }) {
  const [label, icon] = STATUS[status] ?? [status, 'info']
  return <span className={`badge badge-${status}`}><Icon name={icon} />{label}</span>
}
