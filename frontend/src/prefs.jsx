import { createContext, useContext, useEffect, useState } from 'react'

/**
 * CR-034: display preferences — text size (A− / A / A+ / A++) and high contrast. Stored in localStorage: these are
 * non-sensitive display settings only (no tokens, no personal or health data). Applied on <html>.
 */
const KEY = 'rahatcare.displayPrefs'
export const TEXT_SIZES = [{ label: 'A−', name: 'Smaller text' }, { label: 'A', name: 'Normal text' }, { label: 'A+', name: 'Larger text' }, { label: 'A++', name: 'Largest text' }]
const PrefsContext = createContext(null)

function load() {
  try {
    const p = JSON.parse(localStorage.getItem(KEY) ?? '{}')
    return { textSize: [0, 1, 2, 3].includes(p.textSize) ? p.textSize : 1, highContrast: p.highContrast === true }
  } catch { return { textSize: 1, highContrast: false } }
}

export function PrefsProvider({ children }) {
  const [prefs, setPrefs] = useState(load)
  useEffect(() => {
    const root = document.documentElement
    root.dataset.textSize = String(prefs.textSize)
    root.classList.toggle('hc', prefs.highContrast)
    try { localStorage.setItem(KEY, JSON.stringify(prefs)) } catch { /* storage blocked: preferences last for this visit */ }
  }, [prefs])
  return <PrefsContext.Provider value={{ prefs, setPrefs }}>{children}</PrefsContext.Provider>
}

export const usePrefs = () => useContext(PrefsContext)
