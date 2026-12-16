import Icon from './Icon'

/**
 * CR-034: Booked → Caregiver assigned → Arrived → In progress → Done, from the booking's status and arrival time.
 * Each step says done / now / later in words for screen readers (not colour alone).
 */
export default function VisitTimeline({ b }) {
  if (b.status === 'Cancelled') return null
  const assigned = ['Accepted', 'InProgress', 'Completed'].includes(b.status)
  const arrived = !!b.arrivedAt || ['InProgress', 'Completed'].includes(b.status)
  const inProgress = ['InProgress', 'Completed'].includes(b.status)
  const done = b.status === 'Completed'
  const steps = [['Booked', true, 'calendar'], ['Caregiver assigned', assigned, 'user'], ['Arrived', arrived, 'location'],
    ['In progress', inProgress, 'hands'], ['Done', done, 'check']]
  const currentIndex = steps.findIndex(([, isDone]) => !isDone)
  return (
    <ol className="timeline" aria-label="Visit progress">
      {steps.map(([label, isDone, icon], i) => {
        const state = isDone ? 'done' : i === currentIndex ? 'current' : 'later'
        return (
          <li key={label} className={state === 'later' ? '' : state} aria-current={state === 'current' ? 'step' : undefined}>
            <span className="dot"><Icon name={isDone ? 'check' : icon} /></span>
            <span>{label}<span className="sr-only">{state === 'done' ? ' — done' : state === 'current' ? ' — next' : ' — later'}</span></span>
          </li>
        )
      })}
    </ol>
  )
}
