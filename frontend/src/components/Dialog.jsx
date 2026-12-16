import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react'
import { IconTile } from './Icon'

/**
 * CR-034: accessible modal dialog — replaces the browser's confirm()/alert() pop-ups.
 * Focus moves into the dialog (to the safe "No" button by default), Tab stays inside it, Esc cancels, and focus returns
 * to where it was. Large, plainly worded buttons.
 */
export function Dialog({ title, children, icon, tone, actions, onClose, labelledBy = 'dialog-title', initialFocus }) {
  const ref = useRef(null)
  useEffect(() => {
    const previous = document.activeElement
    const node = ref.current
    const focusables = () => [...node.querySelectorAll('button, [href], input, select, textarea, [tabindex]:not([tabindex="-1"])')]
      .filter(el => !el.disabled && el.offsetParent !== null)
    ;(initialFocus?.current ?? node.querySelector('[data-autofocus]') ?? focusables()[0] ?? node).focus()
    const onKey = e => {
      if (e.key === 'Escape') { e.preventDefault(); onClose?.() }
      if (e.key !== 'Tab') return
      const items = focusables()
      if (items.length === 0) return
      const first = items[0], last = items[items.length - 1]
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus() }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus() }
    }
    node.addEventListener('keydown', onKey)
    document.body.style.overflow = 'hidden'
    return () => { node.removeEventListener('keydown', onKey); document.body.style.overflow = ''; previous?.focus?.() }
  }, []) // eslint-disable-line react-hooks/exhaustive-deps
  return (
    <div className="modal-backdrop">
      <div className="dialog" role="dialog" aria-modal="true" aria-labelledby={labelledBy} ref={ref} tabIndex={-1}>
        {icon && <div className="dialog-icon"><IconTile name={icon} tone={tone} /></div>}
        {title && <h2 id={labelledBy}>{title}</h2>}
        <div className="dialog-body">{children}</div>
        {actions && <div className={`dialog-actions ${Array.isArray(actions) && actions.length === 1 ? 'single' : ''}`}>{actions}</div>}
      </div>
    </div>
  )
}

const ConfirmContext = createContext(null)

/**
 * useConfirm(): `await confirm({ title, message, yes, no, tone, icon })` → true / false.
 * tone 'danger' paints the Yes button red (for SOS / cancelling); focus starts on "No" so a tremor can't confirm by accident.
 */
export function ConfirmProvider({ children }) {
  const [request, setRequest] = useState(null)
  const confirm = useCallback(options => new Promise(resolve => setRequest({ ...options, resolve })), [])
  const close = answer => { request?.resolve(answer); setRequest(null) }
  return (
    <ConfirmContext.Provider value={confirm}>
      {children}
      {request && (
        <Dialog title={request.title} icon={request.icon ?? (request.tone === 'danger' ? 'alert' : 'info')}
          tone={request.tone === 'danger' ? 'sos' : request.tone === 'ok' ? 'ok' : undefined} onClose={() => close(false)}
          actions={[
            <button key="no" type="button" className="btn btn-xl btn-ghost" data-autofocus onClick={() => close(false)}>{request.no ?? 'No, go back'}</button>,
            <button key="yes" type="button" className={`btn btn-xl ${request.tone === 'danger' ? 'btn-sos' : request.tone === 'ok' ? 'btn-ok' : ''}`}
              style={request.tone === 'ok' ? { fontSize: 'var(--fs-lg)', minHeight: 'var(--tap-xl)' } : undefined}
              onClick={() => close(true)}>{request.yes ?? 'Yes'}</button>,
          ]}>
          {typeof request.message === 'string' ? <p>{request.message}</p> : request.message}
        </Dialog>
      )}
    </ConfirmContext.Provider>
  )
}

export const useConfirm = () => useContext(ConfirmContext)
