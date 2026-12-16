/**
 * CR-034: one consistent icon set (24×24, rounded 2px strokes, currentColor) instead of emoji.
 * Decorative by default (aria-hidden); pass `label` to make an icon speak (role="img").
 */
const PATHS = {
  home: <><path d="M3 11.5 12 4l9 7.5" /><path d="M5.5 10v9.5h13V10" /><path d="M10 19.5v-5h4v5" /></>,
  calendar: <><rect x="3.5" y="5" width="17" height="15" rx="2.5" /><path d="M3.5 10h17M8 3v4M16 3v4" /><path d="M8 14h2M14 14h2M8 17h2" /></>,
  bath: <><path d="M4 12h16v2.5a5 5 0 0 1-5 5H9a5 5 0 0 1-5-5V12Z" /><path d="M6 12V6.5A2.5 2.5 0 0 1 8.5 4c1.2 0 2.2.8 2.4 2" /><path d="M7 19.5 6 21M17 19.5l1 1.5" /><path d="M10 8.5h2" /></>,
  nurse: <><path d="M6 3v5a4 4 0 0 0 8 0V3" /><path d="M5 3h2M13 3h2" /><path d="M10 12v2.5a5 5 0 0 0 10 0V13" /><circle cx="20" cy="11" r="2" /></>,
  hands: <><path d="M3 13.5 7.5 9l3.5 1.5L13 9" /><path d="M21 13.5 16.5 9l-5 2.5a1.5 1.5 0 0 0 1.4 2.6L15 13l3 3" /><path d="M3 13.5 8 18.5a2 2 0 0 0 2.8 0l.7-.7M18 16l-3.5 3a2 2 0 0 1-2.6 0" /></>,
  physio: <><circle cx="13" cy="4.5" r="2" /><path d="M11 9.5 8 15l3 1.5-1 5" /><path d="M11 9.5 15 11l3-2.5" /><path d="M14 11l-1 4 3.5 3.5V22" /></>,
  pill: <><path d="M10.6 4.6a4.9 4.9 0 0 1 7 7l-6.2 6.2a4.9 4.9 0 0 1-7-7l6.2-6.2Z" /><path d="m7.6 7.6 6.8 6.8" /></>,
  heart: <path d="M12 20s-7.5-4.6-7.5-10A4.3 4.3 0 0 1 12 7.4 4.3 4.3 0 0 1 19.5 10c0 5.4-7.5 10-7.5 10Z" />,
  heartFilled: <path d="M12 20s-7.5-4.6-7.5-10A4.3 4.3 0 0 1 12 7.4 4.3 4.3 0 0 1 19.5 10c0 5.4-7.5 10-7.5 10Z" fill="currentColor" />,
  phone: <path d="M6.5 3.5h3l1.5 4-2 1.5a11 11 0 0 0 6 6l1.5-2 4 1.5v3a2 2 0 0 1-2 2A16.5 16.5 0 0 1 4.5 5.5a2 2 0 0 1 2-2Z" />,
  shield: <><path d="M12 3 4.5 6v5.5c0 4.5 3.2 8.2 7.5 9.5 4.3-1.3 7.5-5 7.5-9.5V6L12 3Z" /><path d="m8.8 12 2.2 2.2 4.3-4.4" /></>,
  alert: <><path d="M12 3.5 2.5 20h19L12 3.5Z" /><path d="M12 10v4.5M12 17.5v.01" /></>,
  sos: <><circle cx="12" cy="12" r="9" /><path d="M12 7.5v5.5M12 16.5v.01" /></>,
  check: <path d="m5 12.5 4.5 4.5L19 7.5" />,
  checkCircle: <><circle cx="12" cy="12" r="9" /><path d="m8 12.3 2.8 2.8L16.5 9" /></>,
  clock: <><circle cx="12" cy="12" r="9" /><path d="M12 7v5l3.5 2" /></>,
  location: <><path d="M12 21s-6.5-6-6.5-11a6.5 6.5 0 0 1 13 0c0 5-6.5 11-6.5 11Z" /><circle cx="12" cy="10" r="2.5" /></>,
  user: <><circle cx="12" cy="8" r="4" /><path d="M4.5 20.5a7.5 7.5 0 0 1 15 0" /></>,
  family: <><circle cx="8" cy="7.5" r="3" /><circle cx="17" cy="9" r="2.5" /><path d="M2.5 20a5.5 5.5 0 0 1 11 0" /><path d="M14 20a4 4 0 0 1 7.5-2" /></>,
  settings: <><circle cx="12" cy="12" r="3" /><path d="M12 2.5v3M12 18.5v3M4.2 6.2l2.1 2.1M17.7 15.7l2.1 2.1M2.5 12h3M18.5 12h3M4.2 17.8l2.1-2.1M17.7 8.3l2.1-2.1" /></>,
  camera: <><path d="M4 8h3l1.5-2.5h7L17 8h3v11H4V8Z" /><circle cx="12" cy="13" r="3.5" /></>,
  chat: <><path d="M4 5h16v11H9l-5 4V5Z" /><path d="M8 9.5h8M8 12.5h5" /></>,
  star: <path d="m12 3.5 2.6 5.4 5.9.8-4.3 4.1 1 5.8L12 16.9l-5.2 2.7 1-5.8L3.5 9.7l5.9-.8L12 3.5Z" />,
  starFilled: <path d="m12 3.5 2.6 5.4 5.9.8-4.3 4.1 1 5.8L12 16.9l-5.2 2.7 1-5.8L3.5 9.7l5.9-.8L12 3.5Z" fill="currentColor" />,
  arrowLeft: <path d="M19 12H5M11 6l-6 6 6 6" />,
  arrowRight: <path d="M5 12h14M13 6l6 6-6 6" />,
  plus: <path d="M12 5v14M5 12h14" />,
  close: <path d="M6 6l12 12M18 6 6 18" />,
  edit: <><path d="M4 20h4L19 9a2.8 2.8 0 0 0-4-4L4 16v4Z" /><path d="m13.5 6.5 4 4" /></>,
  logout: <><path d="M14 4h5v16h-5" /><path d="M10 8l-4 4 4 4M6 12h10" /></>,
  textSize: <><path d="M3 18 7.5 6 12 18M4.7 14h5.6" /><path d="M14 18l3.3-8.5L20.5 18M15.2 15h4.3" /></>,
  contrast: <><circle cx="12" cy="12" r="9" /><path d="M12 3v18a9 9 0 0 0 0-18Z" fill="currentColor" /></>,
  menu: <path d="M4 7h16M4 12h16M4 17h16" />,
  info: <><circle cx="12" cy="12" r="9" /><path d="M12 11v5.5M12 7.5v.01" /></>,
  document: <><path d="M6 3h8l4 4v14H6V3Z" /><path d="M14 3v4h4M9 12h6M9 16h6" /></>,
  sun: <><circle cx="12" cy="12" r="4" /><path d="M12 2.5v2M12 19.5v2M4.6 4.6 6 6M18 18l1.4 1.4M2.5 12h2M19.5 12h2M4.6 19.4 6 18M18 6l1.4-1.4" /></>,
  moon: <path d="M19.5 14.5A8 8 0 0 1 9.5 4.5a8 8 0 1 0 10 10Z" />,
  meal: <><path d="M5 3v8a2 2 0 0 0 4 0V3M7 11v10" /><path d="M16 21V3c2.2 1.3 3 3.6 3 6.5V13h-3" /></>,
  money: <><rect x="3" y="6" width="18" height="12" rx="2" /><circle cx="12" cy="12" r="2.5" /><path d="M6.5 9v.01M17.5 15v.01" /></>,
  eye: <><path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12Z" /><circle cx="12" cy="12" r="2.8" /></>,
  eyeOff: <><path d="M3 3l18 18" /><path d="M10.6 6.1c.5-.1.9-.1 1.4-.1 6 0 9.5 6 9.5 6a17 17 0 0 1-2.8 3.4M6.6 7.2C4 9 2.5 12 2.5 12S6 18.5 12 18.5c1.6 0 3-.4 4.2-1" /></>,
  search: <><circle cx="11" cy="11" r="6.5" /><path d="m16 16 4.5 4.5" /></>,
  refresh: <><path d="M19.5 12a7.5 7.5 0 1 1-2.2-5.3" /><path d="M19.5 4.5v4h-4" /></>,
  chart: <><path d="M4 20V10M10 20V4M16 20v-7M21 20H3" /></>,
  badge: <><path d="M12 3 4.5 6v5.5c0 4.5 3.2 8.2 7.5 9.5 4.3-1.3 7.5-5 7.5-9.5V6L12 3Z" /><path d="m8.8 12 2.2 2.2 4.4-4.4" /></>,
  lock: <><rect x="5" y="10.5" width="14" height="10" rx="2" /><path d="M8 10.5V7.5a4 4 0 0 1 8 0v3" /></>,
}

export const ICON_NAMES = Object.keys(PATHS)

/** Category → icon name (CR-033 Physiotherapy included). */
export const CATEGORY_ICONS = { Bathing: 'bath', Nursing: 'nurse', HelpingHand: 'hands', Physiotherapy: 'physio' }

export default function Icon({ name, label, size, className, strokeWidth = 2 }) {
  const content = PATHS[name] ?? PATHS.info
  return (
    <svg viewBox="0 0 24 24" width={size} height={size} className={className} fill="none" stroke="currentColor" strokeWidth={strokeWidth}
      strokeLinecap="round" strokeLinejoin="round" focusable="false"
      {...(label ? { role: 'img', 'aria-label': label } : { 'aria-hidden': true })}>
      {content}
    </svg>
  )
}

/** A coloured, rounded square holding an icon (service categories, section headers, tiles). */
export function IconTile({ name, tone, className = '' }) {
  return <span className={`icon-tile ${tone ? `tile-${tone}` : ''} ${className}`}><Icon name={name} /></span>
}

/** The tile for a service category. */
export function CategoryTile({ category, className = '' }) {
  return <IconTile name={CATEGORY_ICONS[category] ?? 'hands'} tone={category} className={className} />
}
