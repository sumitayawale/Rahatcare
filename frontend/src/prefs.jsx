import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'

/**
 * CR-034: display preferences — text size and high contrast. Stored in localStorage: these are non-sensitive display
 * settings only (no tokens, no personal or health data). Applied on <html>.
 * Until the person picks a text size, the default follows their role: elders start at A+ (110%), everyone else at A.
 */
const KEY = 'rahatcare.displayPrefs'
export const TEXT_SIZES = [
  { label: 'A−', name: 'Smaller text' }, { label: 'A', name: 'Normal text' }, { label: 'A+', name: 'Large text' },
  { label: 'A++', name: 'Larger text' }, { label: 'A+++', name: 'Largest text' },
]
const SIZES = TEXT_SIZES.map((_, i) => i)
const PrefsContext = createContext(null)

function load() {
  try {
    const p = JSON.parse(localStorage.getItem(KEY) ?? '{}')
    return { textSize: SIZES.includes(p.textSize) ? p.textSize : null, highContrast: p.highContrast === true,
      roleDefault: [1, 2].includes(p.roleDefault) ? p.roleDefault : 1 }
  } catch { return { textSize: null, highContrast: false, roleDefault: 1 } }
}

export function PrefsProvider({ children }) {
  const [stored, setStored] = useState(load)
  const textSize = stored.textSize ?? stored.roleDefault
  useEffect(() => {
    const root = document.documentElement
    root.dataset.textSize = String(textSize)
    root.classList.toggle('hc', stored.highContrast)
    try { localStorage.setItem(KEY, JSON.stringify(stored)) } catch { /* storage blocked: preferences last for this visit */ }
  }, [stored, textSize])
  const setPrefs = useCallback(p => setStored(s => ({ ...s, textSize: p.textSize, highContrast: p.highContrast })), [])
  /** Called with the logged-in role: elders default to A+ (index 2) until they choose a size themselves. */
  const setRole = useCallback(role => setStored(s => {
    const roleDefault = role === 'Elder' ? 2 : 1
    return s.roleDefault === roleDefault ? s : { ...s, roleDefault }
  }), [])
  const value = useMemo(() => ({ prefs: { textSize, highContrast: stored.highContrast }, setPrefs, setRole }), [textSize, stored.highContrast, setPrefs, setRole])
  return <PrefsContext.Provider value={value}>{children}</PrefsContext.Provider>
}

export const usePrefs = () => useContext(PrefsContext)
