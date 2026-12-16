import { useCallback, useRef } from 'react'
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

/**
 * CR-035: synchronous double-submit guard, per action. `run(key, fn)` ignores a call while the SAME key (e.g.
 * "accept-12") is still running — two taps in the same instant send one request — and always releases afterwards.
 * Different keys never block each other. `run(fn)` uses a single default key (for components with one action).
 */
export function useSingleFlight() {
  const running = useRef(new Set())
  return useCallback(async (key, fn) => {
    if (typeof key === 'function') { fn = key; key = 'default' }
    if (running.current.has(key)) return undefined
    running.current.add(key)
    try { return await fn() } finally { running.current.delete(key) }
  }, [])
}

/** Read-only star rating with the number in words for screen readers. */
export function StarsRead({ rating }) {
  return (
    <span className="stars-read">
      <span aria-hidden="true">{[1, 2, 3, 4, 5].map(n => <Icon key={n} name={n <= rating ? 'starFilled' : 'star'} size={22} />)}</span>
      <span className="sr-only">{rating} out of 5 stars</span>
    </span>
  )
}

/** "just now", "5 min ago", "2 h 10 min ago", "3 days ago" — from a UTC instant. */
export function elapsed(iso, now = Date.now()) {
  const t = new Date(iso.endsWith('Z') || /[+-]\d\d:\d\d$/.test(iso) ? iso : iso + 'Z').getTime()
  const min = Math.max(0, Math.round((now - t) / 60000))
  if (min < 1) return 'just now'
  if (min < 60) return `${min} min ago`
  const h = Math.floor(min / 60)
  if (h < 24) return `${h} h${min % 60 ? ` ${min % 60} min` : ''} ago`
  const d = Math.floor(h / 24)
  return `${d} day${d === 1 ? '' : 's'} ago`
}
