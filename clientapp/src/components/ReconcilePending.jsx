import React, { useSyncExternalStore } from 'react'
import './reconcilePending.css'

function canAnimate() {
  try {
    const root = document.documentElement
    const micro = root.getAttribute('data-vc-micro')
    return !document.hidden && !root.hasAttribute('data-vm-lite') && root.getAttribute('data-vm') !== 'off' &&
      (micro !== null ? micro !== 'off' : !['off', 'false'].includes(localStorage.getItem('vc_effects_micro')))
  } catch { return false }
}
function subscribe(notify) {
  const watcher = new MutationObserver(notify)
  watcher.observe(document.documentElement, { attributes: true, attributeFilter: ['data-vc-micro', 'data-vm', 'data-vm-lite'] })
  const storage = e => { if (e.key === null || e.key === 'vc_effects_micro') notify() }
  window.addEventListener('storage', storage)
  document.addEventListener('visibilitychange', notify)
  return () => {
    watcher.disconnect()
    window.removeEventListener('storage', storage)
    document.removeEventListener('visibilitychange', notify)
  }
}

// A ledger alignment mark, not a percentage or calculation. Callers own the real pending branch.
export default function ReconcilePending({ label, scene = 'list', full = false, announce = true }) {
  const animate = useSyncExternalStore(subscribe, canAnimate, () => false)
  return <div className={'reconcile-pending' + (full ? ' reconcile-pending--full' : '')} data-reconcile-scene={scene}
    data-reconcile-animate={animate ? 'on' : 'off'} role={announce ? 'status' : undefined} aria-live={announce ? 'polite' : undefined}>
    <div className="reconcile-pending__surface">
      <svg className="reconcile-pending__mark" viewBox="0 0 64 48" aria-hidden="true" focusable="false">
        <path className="reconcile-pending__rails" d="M8 10h48M8 24h48M8 38h48M14 4v40M50 4v40" />
        <path className="reconcile-pending__balance" d="M18 16h12m4 0h12M18 32h12m4 0h12" />
        <path className="reconcile-pending__probe" d="M32 5v38" />
      </svg>
      <div className="reconcile-pending__copy">{full && <strong>MiniReconcile</strong>}<span>{label}</span></div>
    </div>
  </div>
}
