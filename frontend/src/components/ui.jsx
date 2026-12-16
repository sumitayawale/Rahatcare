import Icon, { IconTile } from './Icon'

/** CR-034 small building blocks: avatar with initials, loading, empty state, section header, chip. */
export function initials(name) {
  const parts = (name ?? '').trim().split(/\s+/).filter(Boolean)
  return ((parts[0]?.[0] ?? '') + (parts.length > 1 ? parts[parts.length - 1][0] : '')).toUpperCase() || '?'
}

export function Avatar({ name, size, tone }) {
  return <span className={`avatar ${size === 'lg' ? 'avatar-lg' : ''} ${tone === 'teal' ? 'avatar-teal' : ''}`} aria-hidden="true">{initials(name)}</span>
}

export function Loading({ text = 'Loading…' }) {
  return <div className="loading" role="status"><span className="spinner" aria-hidden="true" />{text}</div>
}

export function Skeleton({ height = 120 }) {
  return <div className="skeleton" style={{ height }} aria-hidden="true" />
}

export function EmptyState({ icon = 'info', title, children, action }) {
  return (
    <div className="card empty-state">
      <IconTile name={icon} />
      {title && <h3 style={{ margin: 0 }}>{title}</h3>}
      {children && <p>{children}</p>}
      {action}
    </div>
  )
}

export function SectionHeader({ icon, tone, title, id, children }) {
  return (
    <div className="section-head">
      {icon && <IconTile name={icon} tone={tone} />}
      <h2 id={id}>{title}</h2>
      {children}
    </div>
  )
}

export function Chip({ tone = 'neutral', icon, children }) {
  return <span className={`chip chip-${tone}`}>{icon && <Icon name={icon} />}{children}</span>
}
