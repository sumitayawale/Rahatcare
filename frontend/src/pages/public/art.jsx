import { useId } from 'react'
import { SceneBody, SceneDefs } from '../../components/Illustration'

/**
 * CR-039: hand-drawn inline-SVG scenes for the public pages (no photos, no real people, no real names or numbers).
 * Text inside the SVGs is only ever demo wording; every SVG either has a role="img" label or is aria-hidden.
 */
const SANS = 'system-ui, -apple-system, "Segoe UI", Roboto, "Noto Sans", sans-serif'

function useIds() {
  const u = useId().replace(/:/g, '')
  const g = name => `${name}-${u}`
  return { g, url: name => `url(#${g(name)})` }
}

/** The hero scene: the sunlit living room inside a tall arch, with two small "update" cards floating over its edge. */
export function HeroScene({ className = 'pub-hero-art' }) {
  const { g, url } = useIds()
  return (
    <svg viewBox="0 0 640 540" className={className} role="img"
      aria-label="Illustration: a caregiver beside an older man having tea in a sunny living room. Two example phone cards read: Dad is OK today, and Caregiver arrived.">
      <defs>
        <SceneDefs g={g} />
        <clipPath id={g('arch')}><path d="M0 432V176A176 176 0 0 1 176 0H384A176 176 0 0 1 560 176V432Q560 460 532 460H28Q0 460 0 432Z" /></clipPath>
        <radialGradient id={g('halo')} cx=".5" cy=".5" r=".5"><stop offset="0" stopColor="#e9cf93" stopOpacity=".55" /><stop offset="1" stopColor="#e9cf93" stopOpacity="0" /></radialGradient>
        <filter id={g('sh')} x="-20%" y="-20%" width="140%" height="170%"><feDropShadow dx="0" dy="10" stdDeviation="11" floodColor="#14262a" floodOpacity=".18" /></filter>
        <linearGradient id={g('emerald')} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor="#0f6b64" /><stop offset="1" stopColor="#0a3f3b" /></linearGradient>
      </defs>
      <circle cx="540" cy="110" r="150" fill={url('halo')} />
      {/* gold hairline arch, offset behind the picture */}
      <path transform="translate(62 28)" d="M0 432V176A176 176 0 0 1 176 0H384A176 176 0 0 1 560 176V432Q560 460 532 460H28Q0 460 0 432Z" fill="none" stroke="#c9a45c" strokeWidth="2" opacity=".75" />
      <g transform="translate(34 50)" filter={url('sh')}>
        <path d="M0 432V176A176 176 0 0 1 176 0H384A176 176 0 0 1 560 176V432Q560 460 532 460H28Q0 460 0 432Z" fill="#fbf3e2" />
      </g>
      <g transform="translate(34 50)" clipPath={url('arch')}>
        <SceneBody g={g} />
      </g>
      {/* card 1: the daily check-in, as the family abroad sees it */}
      <g className="hero-float" transform="translate(396 22)" filter={url('sh')}>
        <rect width="228" height="82" rx="18" fill="#ffffff" /><rect width="228" height="82" rx="18" fill="none" stroke="#eadfca" />
        <circle cx="40" cy="41" r="21" fill="#e8f2ea" /><path d="m30 41.5 7 7 14-14.5" fill="none" stroke="#1a6338" strokeWidth="4.5" strokeLinecap="round" strokeLinejoin="round" />
        <text x="73" y="36" fontFamily={SANS} fontSize="15" fontWeight="600" fill="#3a4a4d">Daily check-in</text>
        <text x="73" y="60" fontFamily={SANS} fontSize="17" fontWeight="800" fill="#14262a">Dad is OK today</text>
      </g>
      {/* card 2: the caregiver has arrived */}
      <g className="hero-float" transform="translate(6 396)" filter={url('sh')}>
        <rect width="252" height="78" rx="18" fill="#ffffff" /><rect width="252" height="78" rx="18" fill="none" stroke="#eadfca" />
        <rect x="16" y="16" width="46" height="46" rx="14" fill={url('emerald')} />
        <circle cx="39" cy="32" r="6" fill="#e3cf9f" /><path d="M28 51c1-7 5-10 11-10s10 3 11 10" fill="#e3cf9f" />
        <text x="74" y="34" fontFamily={SANS} fontSize="15" fontWeight="600" fill="#3a4a4d">Caregiver arrived</text>
        <text x="74" y="58" fontFamily={SANS} fontSize="18" fontWeight="800" fill="#14262a">10:02 am</text>
        <circle cx="224" cy="39" r="14" fill="#e8f2ea" /><path d="m217.500 39.500 4.500 4.500 8-8.500" fill="none" stroke="#1a6338" strokeWidth="3.500" strokeLinecap="round" strokeLinejoin="round" />
      </g>
      {/* a small "verified" seal */}
      <g transform="translate(560 346)" filter={url('sh')}>
        <circle cx="34" cy="34" r="34" fill={url('emerald')} /><circle cx="34" cy="34" r="29" fill="none" stroke="#c9a45c" strokeWidth="2" opacity=".8" />
        <path d="M34 17 21 22.500v9.500c0 8 5.500 14.500 13 16.500 7.500-2 13-8.500 13-16.500v-9.500L34 17Z" fill="#e3cf9f" />
        <path d="m28 33 4.500 4.500L41 28.500" fill="none" stroke="#0a3f3b" strokeWidth="3.500" strokeLinecap="round" strokeLinejoin="round" />
      </g>
    </svg>
  )
}

/** Two cities and a phone: a family abroad looking after a parent at home. */
export function FamilyAbroadScene({ className = 'pub-family-art' }) {
  const { g, url } = useIds()
  return (
    <svg viewBox="0 0 520 440" className={className} role="img"
      aria-label="Illustration: a skyline in the UAE and a small home in India joined by a dotted line with a heart. A phone in front shows an example card: Mum is OK today.">
      <defs>
        <linearGradient id={g('sky')} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#0f6b64" /><stop offset="1" stopColor="#08332f" /></linearGradient>
        <radialGradient id={g('moon')} cx=".5" cy=".5" r=".5"><stop offset="0" stopColor="#e9cf93" stopOpacity=".5" /><stop offset="1" stopColor="#e9cf93" stopOpacity="0" /></radialGradient>
        <linearGradient id={g('gold')} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor="#ecd49a" /><stop offset="1" stopColor="#c9a45c" /></linearGradient>
        <clipPath id={g('clip')}><rect width="520" height="440" rx="34" /></clipPath>
        <filter id={g('sh')} x="-20%" y="-20%" width="140%" height="150%"><feDropShadow dx="0" dy="12" stdDeviation="12" floodColor="#000" floodOpacity=".3" /></filter>
      </defs>
      <g clipPath={url('clip')}>
        <rect width="520" height="440" fill={url('sky')} />
        <circle cx="260" cy="70" r="170" fill={url('moon')} />
        {[[60, 52], [440, 36], [110, 120], [410, 118], [300, 24]].map(([x, y]) => <circle key={x} cx={x} cy={y} r="2.200" fill="#e3cf9f" opacity=".8" />)}
        {/* UAE skyline (left) */}
        <g fill="#0a3f3b" stroke="#2a8f86" strokeWidth="1.500">
          <rect x="24" y="230" width="44" height="130" /><rect x="72" y="190" width="38" height="170" /><path d="M116 360V150l12-52 12 52v210Z" /><rect x="146" y="214" width="46" height="146" /><rect x="196" y="262" width="34" height="98" />
        </g>
        <g fill="#e3cf9f" opacity=".8">{[[34, 250], [48, 250], [34, 272], [48, 272], [82, 212], [96, 212], [82, 236], [96, 236], [158, 236], [174, 236], [158, 260], [174, 260], [204, 284], [216, 284]].map(([x, y]) => <rect key={`${x}-${y}`} x={x} y={y} width="6" height="9" rx="1.500" />)}</g>
        {/* India: a small home with a lit window and a tree (right) */}
        <path d="M356 360v-66l40-34 40 34v66Z" fill="#0a3f3b" stroke="#2a8f86" strokeWidth="1.500" />
        <path d="M344 296 396 252l52 44" fill="none" stroke={url('gold')} strokeWidth="4" strokeLinecap="round" strokeLinejoin="round" />
        <rect x="380" y="304" width="32" height="32" rx="6" fill="#f2c76e" /><path d="M396 304v32M380 320h32" stroke="#b8924c" strokeWidth="2.500" />
        <path d="M484 360v-44" stroke="#2a8f86" strokeWidth="6" strokeLinecap="round" /><circle cx="484" cy="298" r="22" fill="#127a58" /><circle cx="498" cy="316" r="15" fill="#0f6b64" />
        <rect y="358" width="520" height="90" fill="#08332f" /><path d="M0 360H520" stroke="#c9a45c" strokeWidth="2" opacity=".6" />
        {/* the dotted line between them */}
        <path d="M150 90Q260 -10 396 108" fill="none" stroke={url('gold')} strokeWidth="3" strokeLinecap="round" strokeDasharray="1 11" />
        <g transform="translate(246 46)"><circle cx="14" cy="14" r="22" fill="#08332f" stroke="#c9a45c" strokeWidth="2" /><path d="M14 22s-8-5-8-10.500A4.500 4.500 0 0 1 14 9a4.500 4.500 0 0 1 8 2.500C22 17 14 22 14 22Z" fill={url('gold')} /></g>
        <text x="46" y="388" fontFamily={SANS} fontSize="15" fontWeight="700" fill="#e3cf9f" letterSpacing="1.500">UAE</text>
        <text x="430" y="388" fontFamily={SANS} fontSize="15" fontWeight="700" fill="#e3cf9f" letterSpacing="1.500" textAnchor="middle">INDIA</text>
        {/* the phone */}
        <g transform="translate(178 172) scale(.82)" filter={url('sh')}>
          <rect width="204" height="290" rx="34" fill="#14262a" /><rect x="8" y="8" width="188" height="274" rx="27" fill="#fbf8f2" />
          <rect x="74" y="16" width="56" height="9" rx="4.500" fill="#14262a" />
          <text x="26" y="58" fontFamily={SANS} fontSize="13" fontWeight="700" fill="#566360" letterSpacing=".6">MY PARENTS</text>
          <rect x="22" y="70" width="160" height="92" rx="16" fill="#ffffff" stroke="#eadfca" />
          <circle cx="50" cy="104" r="17" fill="#e8f2ea" /><path d="m41 104.500 6.500 6.500 12.500-13" fill="none" stroke="#1a6338" strokeWidth="4" strokeLinecap="round" strokeLinejoin="round" />
          <text x="76" y="100" fontFamily={SANS} fontSize="13" fontWeight="600" fill="#3a4a4d">Mum</text>
          <text x="76" y="119" fontFamily={SANS} fontSize="15" fontWeight="800" fill="#14262a">is OK today</text>
          <rect x="34" y="132" width="136" height="22" rx="11" fill="#e8f2ea" /><text x="102" y="147.500" textAnchor="middle" fontFamily={SANS} fontSize="12" fontWeight="700" fill="#1a6338">Medicines: 2 of 2 taken</text>
          <rect x="22" y="176" width="160" height="62" rx="16" fill="#ffffff" stroke="#eadfca" />
          <rect x="34" y="190" width="34" height="34" rx="11" fill="#e3eeeb" /><path d="M51 197.500v19M41.500 207h19" stroke="#0c4a45" strokeWidth="4" strokeLinecap="round" />
          <text x="78" y="204" fontFamily={SANS} fontSize="13" fontWeight="600" fill="#3a4a4d">Next visit</text>
          <text x="78" y="222" fontFamily={SANS} fontSize="15" fontWeight="800" fill="#14262a">Nurse · Tue</text>
        </g>
      </g>
    </svg>
  )
}

/** A tiny scene for a service category (decorative). */
export function CategoryArt({ category, className = 'pub-cat-art' }) {
  const { g, url } = useIds()
  const bg = { Bathing: '#e6eef5', Nursing: '#e3eeeb', HelpingHand: '#f6eedb', Physiotherapy: '#f0eaf6' }[category] ?? '#e3eeeb'
  const ink = { Bathing: '#1f5a80', Nursing: '#0c4a45', HelpingHand: '#5c4310', Physiotherapy: '#5e3a8c' }[category] ?? '#0c4a45'
  return (
    <svg viewBox="0 0 200 140" className={className} aria-hidden="true" focusable="false">
      <defs>
        <linearGradient id={g('gold')} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor="#ecd49a" /><stop offset="1" stopColor="#c9a45c" /></linearGradient>
        <clipPath id={g('c')}><rect width="200" height="140" rx="22" /></clipPath>
      </defs>
      <g clipPath={url('c')}>
        <rect width="200" height="140" fill={bg} />
        <circle cx="168" cy="26" r="46" fill="#ffffff" opacity=".55" />
        <rect y="112" width="200" height="28" fill={ink} opacity=".1" />
        {category === 'Bathing' && <>
          <path d="M34 78h132v14a30 30 0 0 1-30 30H64a30 30 0 0 1-30-30V78Z" fill="#ffffff" stroke={ink} strokeWidth="4" strokeLinejoin="round" />
          <path d="M48 78V46a16 16 0 0 1 32 0" fill="none" stroke={ink} strokeWidth="5" strokeLinecap="round" />
          <path d="M52 122l-6 10M148 122l6 10" stroke={ink} strokeWidth="5" strokeLinecap="round" />
          <circle cx="104" cy="66" r="9" fill="#ffffff" stroke={ink} strokeWidth="3" /><circle cx="124" cy="56" r="6" fill="#ffffff" stroke={ink} strokeWidth="3" /><circle cx="140" cy="68" r="7" fill="#ffffff" stroke={ink} strokeWidth="3" />
          <path d="M60 62v6M64 66h-8" stroke={url('gold')} strokeWidth="3.500" strokeLinecap="round" />
          <rect x="150" y="30" width="26" height="34" rx="6" fill={url('gold')} />
        </>}
        {category === 'Nursing' && <>
          <rect x="52" y="22" width="96" height="100" rx="14" fill="#ffffff" stroke={ink} strokeWidth="4" />
          <rect x="82" y="14" width="36" height="16" rx="6" fill={url('gold')} />
          <path d="M66 72h18l8-18 12 34 8-16h22" fill="none" stroke={ink} strokeWidth="5" strokeLinecap="round" strokeLinejoin="round" />
          <path d="M70 100h60" stroke={ink} strokeWidth="4" strokeLinecap="round" opacity=".35" />
          <circle cx="156" cy="100" r="18" fill={ink} /><path d="M156 91v18M147 100h18" stroke="#ffffff" strokeWidth="4.500" strokeLinecap="round" />
        </>}
        {category === 'HelpingHand' && <>
          <path d="M52 66h62v22a28 28 0 0 1-28 28h-6a28 28 0 0 1-28-28V66Z" fill="#ffffff" stroke={ink} strokeWidth="4" strokeLinejoin="round" />
          <path d="M114 74h10a12 12 0 0 1 0 24h-12" fill="none" stroke={ink} strokeWidth="4.500" strokeLinecap="round" />
          <path d="M72 54c-5-7 5-11 0-18M92 54c-5-7 5-11 0-18" fill="none" stroke={ink} strokeWidth="4" strokeLinecap="round" opacity=".6" />
          <path d="M140 56h40l-4 54h-32Z" fill={url('gold')} stroke={ink} strokeWidth="3.500" strokeLinejoin="round" />
          <path d="M150 56a10 10 0 0 1 20 0" fill="none" stroke={ink} strokeWidth="3.500" strokeLinecap="round" />
          <path d="M160 94s-9-5.500-9-11a5 5 0 0 1 9-3 5 5 0 0 1 9 3c0 5.500-9 11-9 11Z" fill="#ffffff" />
        </>}
        {category === 'Physiotherapy' && <>
          <circle cx="96" cy="32" r="12" fill="#ffffff" stroke={ink} strokeWidth="4" />
          <path d="M96 46v36M96 56 72 76M96 56l28-12M96 82 76 120M96 82l22 38" fill="none" stroke={ink} strokeWidth="6" strokeLinecap="round" strokeLinejoin="round" />
          <path d="M124 44c24-6 38 8 36 30" fill="none" stroke={url('gold')} strokeWidth="5" strokeLinecap="round" strokeDasharray="1 9" />
          <rect x="132" y="38" width="30" height="10" rx="5" fill={url('gold')} transform="rotate(-18 147 43)" />
          <path d="M30 120h140" stroke={ink} strokeWidth="4" strokeLinecap="round" opacity=".3" />
        </>}
      </g>
    </svg>
  )
}
