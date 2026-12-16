/** CR-034: the RahatCare mark — two cupped hands holding a heart — and the wordmark. */
export function LogoMark({ className = 'brand-mark' }) {
  return (
    <svg viewBox="0 0 48 48" className={className} aria-hidden="true" focusable="false">
      <rect width="48" height="48" rx="14" fill="#0b5e59" />
      <path d="M24 30.5s-7.2-4.4-7.2-9.6a4.1 4.1 0 0 1 7.2-2.6 4.1 4.1 0 0 1 7.2 2.6c0 5.2-7.2 9.6-7.2 9.6Z" fill="#f2a541" />
      <path d="M8.5 24.5c2.5 6.4 8.6 11 15.5 11s13-4.6 15.5-11" fill="none" stroke="#fff" strokeWidth="3.2" strokeLinecap="round" />
      <path d="M8.5 24.5 7 20.5M39.5 24.5l1.5-4" fill="none" stroke="#fff" strokeWidth="3.2" strokeLinecap="round" />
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
