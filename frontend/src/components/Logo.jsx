import { useId } from 'react'

/** CR-034: the RahatCare mark — champagne-gold cupped hands holding a heart, on a deep emerald tile — and the wordmark. */
export function LogoMark({ className = 'brand-mark' }) {
  const id = useId().replace(/:/g, '')
  return (
    <svg viewBox="0 0 48 48" className={className} aria-hidden="true" focusable="false">
      <defs>
        <linearGradient id={`lg-bg-${id}`} x1="0" y1="0" x2="1" y2="1"><stop offset="0" stopColor="#0f6b64" /><stop offset="1" stopColor="#0a3f3b" /></linearGradient>
        <linearGradient id={`lg-gold-${id}`} x1="0" y1="0" x2="0" y2="1"><stop offset="0" stopColor="#ecd49a" /><stop offset="1" stopColor="#c9a45c" /></linearGradient>
      </defs>
      <rect width="48" height="48" rx="14" fill={`url(#lg-bg-${id})`} />
      <rect x="1" y="1" width="46" height="46" rx="13" fill="none" stroke="#c9a45c" strokeOpacity=".55" />
      <path d="M24 29.8s-7-4.3-7-9.4a4 4 0 0 1 7-2.5 4 4 0 0 1 7 2.5c0 5.1-7 9.4-7 9.4Z" fill={`url(#lg-gold-${id})`} />
      <path d="M8.8 24.2c2.5 6.4 8.4 10.8 15.2 10.8s12.7-4.4 15.2-10.8M8.8 24.2 7.4 20.4M39.2 24.2l1.4-3.8" fill="none"
        stroke={`url(#lg-gold-${id})`} strokeWidth="3" strokeLinecap="round" />
    </svg>
  )
}

export default function Logo() {
  return (
    <>
      <LogoMark />
      <span className="brand-word">Rahat<span>Care</span></span>
    </>
  )
}
