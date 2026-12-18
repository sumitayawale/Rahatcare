import { useId } from 'react'

/**
 * CR-034: a sunlit living room — an elder in an armchair with a cup of tea, a caregiver beside him with a gentle hand
 * on his shoulder, and a phone message from his daughter abroad. An illustration only: no real people, names or numbers.
 */

/** The colours and gradients the living-room scene paints with. Render inside a <defs>; `g(name)` makes ids unique per SVG. */
export function SceneDefs({ g }) {
  return (
    <>
        <linearGradient id={g('room')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#fbf3e2" /><stop offset="1" stopColor="#f1e4c9" /></linearGradient>
        <linearGradient id={g('floor')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#e6d3ad" /><stop offset="1" stopColor="#d9c195" /></linearGradient>
        <linearGradient id={g('sky')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#fffaf0" /><stop offset="1" stopColor="#f7dfa8" /></linearGradient>
        <linearGradient id={g('beam')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#fff6dc" stopOpacity=".9" /><stop offset="1" stopColor="#fff6dc" stopOpacity="0" /></linearGradient>
        <linearGradient id={g('chair')} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor="#11766e" /><stop offset="1" stopColor="#0a3f3b" /></linearGradient>
        <linearGradient id={g('scrubs')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#13807a" /><stop offset="1" stopColor="#0c5a54" /></linearGradient>
        <linearGradient id={g('gold')} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor="#ecd49a" /><stop offset="1" stopColor="#c9a45c" /></linearGradient>
        <radialGradient id={g('glow')} cx=".5" cy=".5" r=".5"><stop offset="0" stopColor="#ffe7a8" /><stop offset="1" stopColor="#ffe7a8" stopOpacity="0" /></radialGradient>
    </>
  )
}

/** The living-room scene itself (560 × 460). Draw it inside a clipped group. */
export function SceneBody({ g }) {
  const url = name => `url(#${g(name)})`
  return (
    <>
        {/* wall trim + floor */}
        <rect y="318" width="560" height="142" fill={url('floor')} />
        <rect y="312" width="560" height="8" fill="#c9a45c" opacity=".45" />
        {/* window with morning light */}
        <circle cx="136" cy="120" r="110" fill={url('glow')} />
        <rect x="62" y="48" width="150" height="176" rx="12" fill={url('sky')} />
        <circle cx="160" cy="96" r="22" fill="#f6cf74" opacity=".9" />
        <path d="M62 136h150M137 48v176" stroke="#c9a45c" strokeWidth="6" />
        <rect x="62" y="48" width="150" height="176" rx="12" fill="none" stroke="#b8924c" strokeWidth="8" />
        <path d="M54 230h166" stroke="#b8924c" strokeWidth="8" strokeLinecap="round" />
        <path d="M70 232h134l120 228H-10Z" fill={url('beam')} opacity=".7" />
        {/* rug */}
        <ellipse cx="300" cy="420" rx="210" ry="30" fill="#d4b98a" opacity=".7" />
        <ellipse cx="300" cy="420" rx="180" ry="22" fill="none" stroke="#c9a45c" strokeWidth="3" opacity=".7" />
        {/* side table with a framed family photo */}
        <rect x="58" y="300" width="104" height="12" rx="5" fill="#7a5a2e" />
        <path d="M70 312v86M150 312v86" stroke="#6a4c25" strokeWidth="8" strokeLinecap="round" />
        <rect x="82" y="244" width="50" height="58" rx="5" fill="#fffdf8" stroke={url('gold')} strokeWidth="5" />
        <circle cx="99" cy="268" r="8" fill="#b07a52" /><circle cx="116" cy="270" r="7" fill="#8d5a3b" />
        <path d="M88 296c3-12 18-14 22-2M106 296c2-10 16-12 20 0" fill="#0f6b64" />
        <path d="M140 300c0-14 6-22 6-22s6 8 6 22Z" fill="#f2c76e" opacity=".85" />
        {/* armchair */}
        <rect x="206" y="196" width="172" height="170" rx="44" fill={url('chair')} />
        <rect x="186" y="286" width="46" height="98" rx="20" fill="#0d5852" />
        <rect x="352" y="286" width="46" height="98" rx="20" fill="#0d5852" />
        <rect x="214" y="318" width="156" height="56" rx="18" fill="#0b4c47" />
        <path d="M206 384h14v22h-14zM364 384h14v22h-14z" fill="#3d2c16" />
        {/* elder: kurta, blanket, tea */}
        <path d="M246 246c10-12 82-12 94 0l10 84h-114Z" fill="#f6ecd9" />
        <path d="M232 318c20-10 100-10 124 0l4 46H228Z" fill={url('gold')} />
        <path d="M244 334h104M240 348h112" stroke="#b8924c" strokeWidth="2.5" opacity=".7" />
        <path d="M262 266c-8 18-6 34 18 36l14-2" fill="none" stroke="#f6ecd9" strokeWidth="18" strokeLinecap="round" />
        <path d="M330 266c8 18 2 34-20 36l-12-2" fill="none" stroke="#f6ecd9" strokeWidth="18" strokeLinecap="round" />
        <rect x="282" y="282" width="28" height="24" rx="6" fill="#ffffff" stroke="#c9a45c" strokeWidth="3" />
        <path d="M310 288c8 0 8 12 0 12" fill="none" stroke="#c9a45c" strokeWidth="3" />
        <path d="M290 274c-4-6 4-10 0-16M302 274c-4-6 4-10 0-16" fill="none" stroke="#b8924c" strokeWidth="2.5" strokeLinecap="round" opacity=".7" />
        <circle cx="288" cy="304" r="8" fill="#a8714a" /><circle cx="304" cy="304" r="8" fill="#a8714a" />
        <rect x="282" y="228" width="16" height="20" rx="6" fill="#a8714a" />
        <circle cx="290" cy="206" r="32" fill="#a8714a" />
        <path d="M258 202c0-24 16-36 32-36s32 12 32 36c-6-14-18-18-32-18s-26 4-32 18Z" fill="#f1efea" />
        <path d="M276 222c6 6 22 6 28 0" fill="none" stroke="#f1efea" strokeWidth="5" strokeLinecap="round" />
        <circle cx="279" cy="207" r="7" fill="none" stroke="#5c4310" strokeWidth="2.5" /><circle cx="301" cy="207" r="7" fill="none" stroke="#5c4310" strokeWidth="2.5" />
        <path d="M286 207h8" stroke="#5c4310" strokeWidth="2.5" />
        <path d="M282 232c4 3 12 3 16 0" fill="none" stroke="#6a3f26" strokeWidth="2.5" strokeLinecap="round" />
        {/* caregiver, hand on his shoulder */}
        <path d="M414 212c12-8 52-8 62 0l8 168h-80Z" fill={url('scrubs')} />
        <path d="M430 210l14 18 14-18" fill="none" stroke="#e3cf9f" strokeWidth="4" strokeLinejoin="round" />
        <path d="M440 300h28" stroke="#e3cf9f" strokeWidth="3" />
        <rect x="414" y="376" width="22" height="46" rx="8" fill="#0a3f3b" /><rect x="454" y="376" width="22" height="46" rx="8" fill="#0a3f3b" />
        <path d="M418 230c-30 6-58 14-84 22" fill="none" stroke="#11766e" strokeWidth="18" strokeLinecap="round" />
        <circle cx="330" cy="254" r="10" fill="#8d5a3b" />
        <rect x="437" y="182" width="16" height="22" rx="6" fill="#8d5a3b" />
        <circle cx="445" cy="166" r="28" fill="#8d5a3b" />
        <path d="M417 164c0-20 14-30 28-30s28 10 28 28c-8-10-18-14-30-14-12 0-20 6-26 16Z" fill="#2b1b12" />
        <circle cx="468" cy="146" r="12" fill="#2b1b12" />
        <path d="M436 180c4 4 12 4 16 0" fill="none" stroke="#5a3420" strokeWidth="2.5" strokeLinecap="round" />
        <circle cx="436" cy="168" r="2.6" fill="#2b1b12" /><circle cx="454" cy="168" r="2.6" fill="#2b1b12" />
        {/* plant */}
        <path d="M500 330h44l-6 60h-32Z" fill="#b8924c" />
        <path d="M522 330c-4-40-30-56-36-84 20 10 34 34 36 84ZM522 330c0-44 14-70 30-88 2 30-12 60-30 88ZM522 330c-14-26-38-30-52-44 22 0 44 14 52 44Z" fill="#2f7d57" />
    </>
  )
}

export default function CareIllustration({ className = 'hero-art' }) {
  const u = useId().replace(/:/g, '')
  const g = name => `${name}-${u}`
  const url = name => `url(#${g(name)})`
  return (
    <svg viewBox="0 0 560 460" className={className} role="img"
      aria-label="Illustration: a caregiver beside an older man having tea in a sunny living room. A phone message from his daughter says: Dad is OK today.">
      <defs>
        <SceneDefs g={g} />
        <clipPath id={g('clip')}><rect width="560" height="460" rx="40" /></clipPath>
        <filter id={g('shadow')} x="-20%" y="-20%" width="140%" height="160%"><feDropShadow dx="0" dy="8" stdDeviation="10" floodColor="#14262a" floodOpacity=".16" /></filter>
      </defs>
      <g clipPath={url('clip')}>
        <SceneBody g={g} />
        {/* the family-abroad update */}
        <g filter={url('shadow')} transform="translate(340 34)">
          <rect width="196" height="84" rx="18" fill="#ffffff" />
          <rect width="196" height="84" rx="18" fill="none" stroke="#eadfca" />
          <path d="M150 84l10 14 4-14Z" fill="#ffffff" />
          <circle cx="36" cy="42" r="20" fill="#f6eedb" stroke="#c9a45c" strokeWidth="2.5" />
          <text x="36" y="49" textAnchor="middle" fontFamily="system-ui, sans-serif" fontSize="19" fontWeight="800" fill="#5c4310">P</text>
          <text x="66" y="36" fontFamily="system-ui, sans-serif" fontSize="16" fontWeight="800" fill="#14262a">Priya</text>
          <text x="66" y="60" fontFamily="system-ui, sans-serif" fontSize="15" fontWeight="600" fill="#1a6338">Dad is OK today ✓</text>
        </g>
      </g>
    </svg>
  )
}
