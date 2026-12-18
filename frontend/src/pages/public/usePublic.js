import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'

/** CR-039: sets the page title and meta description for a public page, and puts the old ones back when leaving it. */
export function usePageMeta(title, description) {
  useEffect(() => {
    const before = document.title
    const meta = document.querySelector('meta[name="description"]')
    const beforeDesc = meta?.getAttribute('content')
    document.title = title
    if (meta && description) meta.setAttribute('content', description)
    return () => { document.title = before; if (meta && beforeDesc != null) meta.setAttribute('content', beforeDesc) }
  }, [title, description])
}

/**
 * Subtle fade-up on scroll. Sections carry data-reveal; the CSS only hides them when this hook has run, JS is on and the
 * visitor has not asked for reduced motion — so nothing essential is ever hidden without JavaScript.
 */
export function useReveal() {
  const { pathname } = useLocation()
  useEffect(() => {
    const root = document.documentElement
    if (typeof IntersectionObserver === 'undefined') return
    const nodes = [...document.querySelectorAll('[data-reveal]')]
    const io = new IntersectionObserver(entries => entries.forEach(e => {
      if (e.isIntersecting || e.boundingClientRect.top < 0) { e.target.classList.add('is-in'); io.unobserve(e.target) }
    }), { rootMargin: '0px 0px -6% 0px', threshold: 0.05 })
    nodes.forEach(n => io.observe(n))
    root.classList.add('pub-js')
    return () => { io.disconnect(); root.classList.remove('pub-js') }
  }, [pathname])
}

/**
 * Scroll to the top on each public page change, or to the #anchor. Content above an anchor (e.g. the services list)
 * loads after the first paint and pushes the target down, so the scroll is re-applied while the page height settles
 * (up to 4 s), and stops as soon as the visitor scrolls, taps or presses a key themselves.
 */
export function ScrollToTop() {
  const { pathname, hash } = useLocation()
  useEffect(() => {
    if (!hash) { window.scrollTo(0, 0); return }
    const id = decodeURIComponent(hash.slice(1))
    let stopped = false
    const go = () => { if (!stopped) document.getElementById(id)?.scrollIntoView() }
    const stop = () => { stopped = true }
    go()
    const ro = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(go)
    ro?.observe(document.body)
    const timer = setTimeout(() => { stop(); ro?.disconnect() }, 4000)
    const events = ['wheel', 'touchstart', 'keydown', 'mousedown']
    events.forEach(e => window.addEventListener(e, stop, { passive: true, once: true }))
    return () => { stop(); clearTimeout(timer); ro?.disconnect(); events.forEach(e => window.removeEventListener(e, stop)) }
  }, [pathname, hash])
  return null
}
