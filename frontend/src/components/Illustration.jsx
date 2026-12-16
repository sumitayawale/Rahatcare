/**
 * CR-034: friendly, abstract illustration of a caregiver supporting an elder at home (no photos, no real people).
 * Decorative: the page text carries the meaning.
 */
export default function CareIllustration({ className = 'hero-art' }) {
  return (
    <svg viewBox="0 0 520 420" className={className} aria-hidden="true" focusable="false">
      <defs>
        <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#fdf0dc" /><stop offset="1" stopColor="#e2f1ee" /></linearGradient>
      </defs>
      <rect x="10" y="20" width="500" height="380" rx="48" fill="url(#sky)" />
      {/* window + sun */}
      <rect x="330" y="60" width="130" height="110" rx="14" fill="#fff" stroke="#dcd3c4" strokeWidth="4" />
      <path d="M395 60v110M330 115h130" stroke="#dcd3c4" strokeWidth="4" />
      <circle cx="430" cy="90" r="16" fill="#f2a541" />
      {/* plant */}
      <rect x="62" y="300" width="46" height="52" rx="10" fill="#8a4300" opacity=".85" />
      <path d="M85 300c-22-30-6-60 0-66 8 10 20 36 0 66Z" fill="#1b6b3a" /><path d="M85 300c10-26 34-34 44-30-6 18-22 30-44 30Z" fill="#2f8a52" />
      {/* armchair */}
      <rect x="150" y="250" width="190" height="90" rx="30" fill="#0b5e59" />
      <rect x="132" y="230" width="44" height="120" rx="22" fill="#07443f" /><rect x="316" y="230" width="44" height="120" rx="22" fill="#07443f" />
      <rect x="170" y="340" width="16" height="30" rx="6" fill="#07443f" /><rect x="306" y="340" width="16" height="30" rx="6" fill="#07443f" />
      {/* elder (seated) */}
      <circle cx="245" cy="150" r="34" fill="#c98b62" />
      <path d="M212 140c2-30 64-34 66 2-8-10-22-14-34-12-14 2-24 6-32 10Z" fill="#e9e4dc" />
      <path d="M200 270c0-50 20-80 45-80s45 30 45 80Z" fill="#f2a541" />
      <path d="M215 268h62v28h-62z" fill="#3f4d52" />
      {/* caregiver (standing, hand on elder's shoulder) */}
      <circle cx="355" cy="170" r="30" fill="#8d5b3e" />
      <path d="M325 162c0-28 60-30 60 0-10-12-50-12-60 0Z" fill="#1b2a2e" />
      <path d="M320 330c0-70 10-125 35-125s35 55 35 125Z" fill="#ffffff" stroke="#0b5e59" strokeWidth="5" />
      <path d="M330 235c-30 10-50 18-62 26" stroke="#8d5b3e" strokeWidth="14" strokeLinecap="round" fill="none" />
      <path d="M345 210v40h20v-40" fill="none" stroke="#0b5e59" strokeWidth="5" strokeLinecap="round" />
      {/* heart */}
      <path d="M296 112s-14-8-14-18a8 8 0 0 1 14-5 8 8 0 0 1 14 5c0 10-14 18-14 18Z" fill="#b42318" />
    </svg>
  )
}
