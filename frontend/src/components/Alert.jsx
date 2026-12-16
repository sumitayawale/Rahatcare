import Icon from './Icon'

const ICON = { error: 'alert', success: 'checkCircle', warning: 'alert', info: 'info' }
/** Friendly banner. Errors get a plain lead-in; the server's exact message follows unchanged. */
const LEAD = { error: "Sorry — that didn't work." }

export default function Alert({ type = 'error', title, children }) {
  if (!children) return null
  const lead = title ?? LEAD[type]
  return (
    <div className={`alert alert-${type}`} role={type === 'error' ? 'alert' : 'status'}>
      <Icon name={ICON[type] ?? 'info'} />
      <div>{lead && <strong>{lead}</strong>}{children}</div>
    </div>
  )
}
