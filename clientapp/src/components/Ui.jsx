import React, { useEffect, useRef } from 'react'
import { fmtMoney } from '../api'

export function Icon({ name, size = 16 }) {
  const p = { width: size, height: size, viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', strokeWidth: 2, strokeLinecap: 'round', strokeLinejoin: 'round', 'aria-hidden': true }
  switch (name) {
    case 'brand': return <svg {...p}><path d="M12 3v18" /><path d="M5 8h14" /><path d="M5 8l-3 7a3 3 0 0 0 6 0l-3-7z" /><path d="M19 8l-3 7a3 3 0 0 0 6 0l-3-7z" /></svg>
    case 'dash': return <svg {...p}><rect x="3" y="3" width="7" height="9" rx="1" /><rect x="14" y="3" width="7" height="5" rx="1" /><rect x="14" y="12" width="7" height="9" rx="1" /><rect x="3" y="16" width="7" height="5" rx="1" /></svg>
    case 'threeway': return <svg {...p}><circle cx="6" cy="6" r="3" /><circle cx="18" cy="6" r="3" /><circle cx="12" cy="18" r="3" /><path d="M8.5 7.5L11 15M15.5 7.5L13 15M9 6h6" /></svg>
    case 'dispute': return <svg {...p}><path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z" /><line x1="12" y1="9" x2="12" y2="13" /><line x1="12" y1="17" x2="12.01" y2="17" /></svg>
    case 'aging': return <svg {...p}><circle cx="12" cy="12" r="10" /><polyline points="12 6 12 12 16 14" /></svg>
    case 'users': return <svg {...p}><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M23 21v-2a4 4 0 0 0-3-3.87" /><path d="M16 3.13a4 4 0 0 1 0 7.75" /></svg>
    case 'doc': return <svg {...p}><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><polyline points="14 2 14 8 20 8" /><path d="M9 15l2 2 4-4" /></svg>
    case 'bar': return <svg {...p}><line x1="18" y1="20" x2="18" y2="10" /><line x1="12" y1="20" x2="12" y2="4" /><line x1="6" y1="20" x2="6" y2="14" /></svg>
    case 'sliders': return <svg {...p}><line x1="4" y1="21" x2="4" y2="14" /><line x1="4" y1="10" x2="4" y2="3" /><line x1="12" y1="21" x2="12" y2="12" /><line x1="12" y1="8" x2="12" y2="3" /><line x1="20" y1="21" x2="20" y2="16" /><line x1="20" y1="12" x2="20" y2="3" /><line x1="1" y1="14" x2="7" y2="14" /><line x1="9" y1="8" x2="15" y2="8" /><line x1="17" y1="16" x2="23" y2="16" /></svg>
    case 'org': return <svg {...p}><path d="M3 21h18" /><path d="M5 21V7l8-4v18" /><path d="M19 21V11l-6-4" /><path d="M9 9v.01M9 12v.01M9 15v.01M9 18v.01" /></svg>
    case 'search': return <svg {...p}><circle cx="11" cy="11" r="8" /><line x1="21" y1="21" x2="16.65" y2="16.65" /></svg>
    case 'menu': return <svg {...p}><line x1="3" y1="12" x2="21" y2="12" /><line x1="3" y1="6" x2="21" y2="6" /><line x1="3" y1="18" x2="21" y2="18" /></svg>
    case 'plus': return <svg {...p}><line x1="12" y1="5" x2="12" y2="19" /><line x1="5" y1="12" x2="19" y2="12" /></svg>
    case 'close': return <svg {...p}><line x1="18" y1="6" x2="6" y2="18" /><line x1="6" y1="6" x2="18" y2="18" /></svg>
    case 'file': return <svg {...p}><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z" /><polyline points="14 2 14 8 20 8" /></svg>
    case 'printer': return <svg {...p}><polyline points="6 9 6 2 18 2 18 9" /><path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2" /><rect x="6" y="14" width="12" height="8" /></svg>
    case 'edit': return <svg {...p}><path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7" /><path d="M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z" /></svg>
    case 'trash': return <svg {...p}><polyline points="3 6 5 6 21 6" /><path d="M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2" /></svg>
    case 'zap': return <svg {...p}><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2" /></svg>
    case 'chevDown': return <svg {...p}><polyline points="6 9 12 15 18 9" /></svg>
    case 'chevRight': return <svg {...p}><polyline points="9 18 15 12 9 6" /></svg>
    case 'panelOpen': return <svg {...p}><rect x="3" y="3" width="18" height="18" rx="2" /><line x1="9" y1="3" x2="9" y2="21" /><polyline points="14 9 17 12 14 15" /></svg>
    case 'panelClose': return <svg {...p}><rect x="3" y="3" width="18" height="18" rx="2" /><line x1="9" y1="3" x2="9" y2="21" /><polyline points="16 15 13 12 16 9" /></svg>
    default: return <svg {...p}><circle cx="12" cy="12" r="9" /></svg>
  }
}

export function Badge({ text, css }) { return <span className={`badge ${css || 'secondary'}`}>{text}</span> }
export function Flash({ msg }) { return msg ? <div className={`flash ${msg.ok ? 'ok' : 'err'}`}>{msg.text}</div> : null }
export function Field({ label, children }) { return <div style={{ flex: 1, minWidth: 0 }}><label>{label}</label>{children}</div> }

export function Pager({ page, pageSize, totalCount, totalPages, onPage, onPageSize }) {
  return (
    <div className="pager">
      <div className="tnum">
        Trang <strong>{page}</strong> / <strong>{Math.max(1, totalPages || 1)}</strong> · Tổng <strong>{totalCount ?? 0}</strong> bản ghi
      </div>
      <div className="pager-right">
        <span>Số dòng/trang:</span>
        <select aria-label="Số dòng mỗi trang" value={pageSize} onChange={e => onPageSize(Number(e.target.value))}>
          <option value={15}>15</option>
          <option value={25}>25</option>
          <option value={50}>50</option>
        </select>
        <button type="button" className="btn ghost xs" disabled={page <= 1} onClick={() => onPage(page - 1)}>← Trước</button>
        <button type="button" className="btn ghost xs" disabled={page >= (totalPages || 1)} onClick={() => onPage(page + 1)}>Sau →</button>
      </div>
    </div>
  )
}

export function Modal({ title, onClose, wide, small, children, footer }) {
  const downOnBackdrop = useRef(false)
  useEffect(() => {
    const h = (e) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [onClose])
  return (
    <div
      className="modal-bg"
      onMouseDown={e => { downOnBackdrop.current = e.target === e.currentTarget }}
      onClick={e => { if (downOnBackdrop.current && e.target === e.currentTarget) onClose(); downOnBackdrop.current = false }}
    >
      <div className={`modal ${wide ? 'wide' : ''} ${small ? 'sm' : ''}`} role="dialog" aria-modal="true" aria-label={title} onClick={e => e.stopPropagation()}>
        <div className="modal-head">
          <h2>{title}</h2>
          <button type="button" className="btn gray xs" onClick={onClose} aria-label="Đóng"><Icon name="close" size={14} /></button>
        </div>
        <div className="modal-body">{children}</div>
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </div>
  )
}

export function Drawer({ title, subtitle, badge, onClose, children, footer }) {
  const downOnBackdrop = useRef(false)
  useEffect(() => {
    const h = (e) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [onClose])
  return (
    <div
      className="drawer-bg"
      onMouseDown={e => { downOnBackdrop.current = e.target === e.currentTarget }}
      onClick={e => { if (downOnBackdrop.current && e.target === e.currentTarget) onClose(); downOnBackdrop.current = false }}
    >
      <aside className="drawer-panel" role="dialog" aria-modal="true" aria-label={title} onClick={e => e.stopPropagation()}>
        <div className="drawer-head">
          <div>
            <div className="row" style={{ gap: 8 }}>
              <h2 className="drawer-title">{title}</h2>
              {badge}
            </div>
            {subtitle && <div className="drawer-sub">{subtitle}</div>}
          </div>
          <button type="button" className="btn gray xs" onClick={onClose} aria-label="Đóng chi tiết"><Icon name="close" size={14} /></button>
        </div>
        <div className="drawer-body">{children}</div>
        {footer && <div className="drawer-foot">{footer}</div>}
      </aside>
    </div>
  )
}

export function AgingBars({ a }) {
  const items = [
    ['Trong hạn', a.current, '#059669'],
    ['0–30 ngày', a.b1_30 ?? a.b0_30 ?? 0, '#0284c7'],
    ['31–60 ngày', a.b31_60 ?? 0, '#d97706'],
    ['61–90 ngày', a.b61_90 ?? 0, '#f97316'],
    ['>90 ngày', a.over90 ?? 0, '#dc2626']
  ]
  const max = Math.max(1, ...items.map(i => i[1]))
  return (
    <div>
      {items.map(([lbl, val, color], i) => (
        <div className="bar-row" key={i}>
          <div className="bar-lbl">{lbl}</div>
          <div className="bar-track"><div className="bar-fill" style={{ width: `${val > 0 ? Math.max(3, (val / max) * 100) : 0}%`, background: color }} /></div>
          <div className="bar-val">{fmtMoney(val)}</div>
        </div>
      ))}
    </div>
  )
}
