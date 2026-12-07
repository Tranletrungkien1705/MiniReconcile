import React, { useEffect, useState } from 'react'
import { Routes, Route, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api, fmtMoney, fmtDate, SSTATUS } from './api'

const Icon = {
  Scale: () => <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M12 3v18"/><path d="M5 8h14"/><path d="M5 8l-3 7a3 3 0 0 0 6 0l-3-7z"/><path d="M19 8l-3 7a3 3 0 0 0 6 0l-3-7z"/></svg>,
  Home: () => <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><rect x="3" y="3" width="7" height="9"/><rect x="14" y="3" width="7" height="5"/><rect x="14" y="12" width="7" height="9"/><rect x="3" y="16" width="7" height="5"/></svg>,
  Users: () => <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>,
  CheckDoc: () => <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><path d="M9 15l2 2 4-4"/></svg>,
  Search: () => <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><circle cx="11" cy="11" r="8"/><line x1="21" y1="21" x2="16.65" y2="16.65"/></svg>,
  Menu: () => <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><line x1="3" y1="12" x2="21" y2="12"/><line x1="3" y1="6" x2="21" y2="6"/><line x1="3" y1="18" x2="21" y2="18"/></svg>,
  Plus: () => <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round"><line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/></svg>,
  External: () => <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/></svg>,
  Close: () => <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>,
  Download: () => <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="7 10 12 15 17 10"/><line x1="12" y1="15" x2="12" y2="3"/></svg>
}

const MODULES = [
  {
    key: 'overview', label: 'Tổng quan', to: '/', icon: Icon.Home,
    items: [
      { label: 'Điều hành công nợ', to: '/' },
      { label: 'Danh sách đối tác', to: '/partners' }
    ]
  },
  {
    key: 'partners', label: 'Đối tác & Công nợ', to: '/partners', icon: Icon.Users,
    items: [
      { label: 'Danh bạ & Dư nợ', to: '/partners' },
      { label: 'Thêm đối tác mới', action: 'newPartner' }
    ]
  },
  {
    key: 'statements', label: 'Bảng đối soát', to: '/statements', icon: Icon.CheckDoc,
    items: [
      { label: 'Tất cả bảng đối soát', to: '/statements' },
      { label: 'Lập bảng đối soát mới', action: 'newStatement' }
    ]
  }
]

function Badge({ text, css }) { return <span className={`badge ${css || 'secondary'}`}>{text}</span> }
function Flash({ msg }) { return msg ? <div className={`flash ${msg.ok ? 'ok' : 'err'}`}>{msg.text}</div> : null }

function downloadCsv(filename, headers, rows) {
  const esc = v => `"${String(v ?? '').replace(/"/g, '""')}"`
  const csv = [headers.map(esc).join(','), ...rows.map(r => r.map(esc).join(','))].join('\n')
  const blob = new Blob(['\uFEFF' + csv], { type: 'text/csv;charset=utf-8;' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url; a.download = filename; a.click()
  URL.revokeObjectURL(url)
}

function Drawer({ title, subtitle, onClose, footer, children }) {
  useEffect(() => {
    const h = e => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [onClose])
  return (
    <div className="drawer-bg" onClick={onClose}>
      <div className="drawer" role="dialog" aria-modal="true" aria-label={title} onClick={e => e.stopPropagation()}>
        <div className="drawer-head">
          <div>
            <h2>{title}</h2>
            {subtitle && <div className="muted" style={{ marginTop: 2 }}>{subtitle}</div>}
          </div>
          <button className="btn gray sm" onClick={onClose}><Icon.Close /> Đóng</button>
        </div>
        <div className="drawer-body">{children}</div>
        {footer && <div className="drawer-foot">{footer}</div>}
      </div>
    </div>
  )
}

function Modal({ title, onClose, children }) {
  useEffect(() => {
    const h = e => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [onClose])
  return (
    <div className="modal-bg" onClick={onClose}>
      <div className="modal" role="dialog" aria-modal="true" aria-label={title} onClick={e => e.stopPropagation()}>
        <div className="modal-head"><h2>{title}</h2><button className="btn gray sm" onClick={onClose}><Icon.Close /> Đóng</button></div>
        <div className="modal-body">{children}</div>
      </div>
    </div>
  )
}

function AgingBars({ a }) {
  const items = [
    ['Trong hạn', a.current, '#059669'],
    ['Quá hạn 1–30N', a.b1_30, '#0284c7'],
    ['Quá hạn 31–60N', a.b31_60, '#d97706'],
    ['Quá hạn 61–90N', a.b61_90, '#f97316'],
    ['Quá hạn >90N', a.over90, '#dc2626']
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

function PartnerDrawer({ id, onClose, onChanged, onOpenCreateStatement }) {
  const [p, setP] = useState(null)
  const [msg, setMsg] = useState(null)
  const [e, setE] = useState({ docNo: '', type: 0, amount: '', dueDate: '' })
  const load = () => api.partner(id).then(r => setP(r.data))
  useEffect(() => { load() }, [id])
  const flash = (ok, text) => { setMsg({ ok, text }); setTimeout(() => setMsg(null), 3500) }
  const add = async () => {
    try {
      const r = await api.addEntry(id, { docNo: e.docNo, type: Number(e.type), amount: Number(e.amount), dueDate: e.dueDate || null })
      flash(true, r.data.msg)
      setE({ docNo: '', type: 0, amount: '', dueDate: '' })
      load(); onChanged()
    } catch (er) { flash(false, er.message) }
  }
  if (!p) return <Drawer title="Đang tải hồ sơ đối tác..." onClose={onClose}><p className="muted">Đang truy xuất công nợ...</p></Drawer>

  return (
    <Drawer
      title={`${p.name} (${p.code})`}
      subtitle={`SĐT: ${p.phone || '—'} · Dư nợ đầu kỳ: ${fmtMoney(p.openingBalance)}`}
      onClose={onClose}
      footer={
        <>
          <div className="row">
            <a className="btn ghost sm" href={api.exportExcelUrl()}>Xuất Excel (.xlsx)</a>
            <a className="btn ghost sm" href={api.exportPdfUrl({ partnerId: p.id })} target="_blank" rel="noreferrer">In / Tải PDF</a>
            <button className="btn ghost sm" onClick={() => downloadCsv(`congno-${p.code}.csv`, ['Ngay', 'ChungTu', 'Loai', 'SoTien', 'HanTT', 'TrangThai'], p.ledger.map(l => [fmtDate(l.entryDate), l.docNo, l.typeText, l.amount, fmtDate(l.dueDate), l.frozen ? 'DaDoiSoat' : 'ChuaDoiSoat']))}><Icon.Download /> Xuất CSV</button>
          </div>
          <button className="btn sm" onClick={() => onOpenCreateStatement(p.id)}>+ Lập bảng đối soát</button>
        </>
      }
    >
      <Flash msg={msg} />
      <div className="dl">
        <div className="dl-item"><span className="k">Mã đối tác</span><span className="v mono">{p.code}</span></div>
        <div className="dl-item"><span className="k">Dư nợ đầu kỳ</span><span className="v tnum">{fmtMoney(p.openingBalance)}</span></div>
        <div className="dl-item"><span className="k">Dư nợ hiện tại</span><span className="v tnum" style={{ color: p.balance > 0 ? 'var(--err)' : 'var(--ok)' }}>{fmtMoney(p.balance)}</span></div>
      </div>

      <div className="section-h"><span>Phân bổ tuổi nợ FIFO</span></div>
      <AgingBars a={p.aging} />

      <div className="section-h"><span>Sổ cái công nợ ({p.ledger.length} bút toán)</span></div>
      <div className="table-wrap" style={{ maxHeight: 240 }}>
        <table>
          <thead><tr><th>Ngày</th><th>Chứng từ</th><th>Loại</th><th className="right">Số tiền</th><th>Hạn TT</th></tr></thead>
          <tbody>
            {p.ledger.map(l => (
              <tr key={l.id}>
                <td>{fmtDate(l.entryDate)}</td>
                <td><span className="mono">{l.docNo || '—'}</span> {l.frozen && <span className="badge primary" style={{ marginLeft: 4 }}>Đã đối soát</span>}</td>
                <td style={{ color: l.type === 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 600 }}>{l.typeText}</td>
                <td className="right tnum" style={{ fontWeight: 600 }}>{fmtMoney(l.amount)}</td>
                <td>{fmtDate(l.dueDate)}</td>
              </tr>
            ))}
            {p.ledger.length === 0 && <tr><td colSpan={5} className="muted center" style={{ padding: 18 }}>Chưa có phát sinh.</td></tr>}
          </tbody>
        </table>
      </div>

      <div className="card" style={{ background: 'var(--surface-subtle)', marginTop: 16, marginBottom: 0 }}>
        <div style={{ fontWeight: 700, marginBottom: 10 }}>Ghi phát sinh công nợ / thanh toán</div>
        <div className="row" style={{ gap: 10 }}>
          <div style={{ flex: 1, minWidth: 120 }}><label>Số chứng từ</label><input placeholder="HD-2026 / PT-01" value={e.docNo} onChange={ev => setE({ ...e, docNo: ev.target.value })} /></div>
          <div style={{ flex: 1, minWidth: 130 }}><label>Loại nghiệp vụ</label><select value={e.type} onChange={ev => setE({ ...e, type: ev.target.value })}><option value={0}>Ghi nợ (Hóa đơn)</option><option value={1}>Thanh toán (Phiếu thu)</option></select></div>
          <div style={{ flex: 1, minWidth: 120 }}><label>Số tiền (VND)</label><input type="number" placeholder="0" value={e.amount} onChange={ev => setE({ ...e, amount: ev.target.value })} /></div>
          <div style={{ flex: 1, minWidth: 130 }}><label>Hạn thanh toán</label><input type="date" value={e.dueDate} onChange={ev => setE({ ...e, dueDate: ev.target.value })} /></div>
        </div>
        <div style={{ marginTop: 10, display: 'flex', justifyContent: 'flex-end' }}>
          <button className="btn sm" onClick={add} disabled={!Number(e.amount)}>Ghi bút toán</button>
        </div>
      </div>
    </Drawer>
  )
}

function StatementDrawer({ id, onClose, onChanged }) {
  const [s, setS] = useState(null)
  const [msg, setMsg] = useState(null)
  const [note, setNote] = useState('')
  const load = () => api.statement(id).then(r => setS(r.data))
  useEffect(() => { load() }, [id])
  const flash = (ok, text) => { setMsg({ ok, text }); setTimeout(() => setMsg(null), 3500) }
  const act = async (status, n) => {
    try {
      const r = await api.setStatus(id, status, n)
      flash(true, r.data.msg); load(); onChanged()
    } catch (e) { flash(false, e.message) }
  }
  if (!s) return <Drawer title="Đang tải bảng đối soát..." onClose={onClose}><p className="muted">Đang tải dữ liệu...</p></Drawer>

  const steps = ['Nháp', 'Đã gửi', s.status === 3 ? 'Khiếu nại' : 'Xác nhận', 'Đã chốt']
  const curIdx = s.status === 4 ? 3 : s.status === 3 ? 2 : s.status

  return (
    <Drawer
      title={`Bảng đối soát ${s.no}`}
      subtitle={`Đối tác: ${s.partner} · Kỳ: ${fmtDate(s.fromDate)} – ${fmtDate(s.toDate)}`}
      onClose={onClose}
      footer={
        <>
          <div className="row">
            <a className="btn ghost sm" href={api.exportExcelUrl()}>Xuất Excel (.xlsx)</a>
            <a className="btn ghost sm" href={api.exportPdfUrl({ statementId: s.id })} target="_blank" rel="noreferrer">In / Tải PDF</a>
            <button className="btn ghost sm" onClick={() => downloadCsv(`${s.no}.csv`, ['Ngay', 'ChungTu', 'Loai', 'SoTien'], s.lines.map(l => [fmtDate(l.entryDate), l.docNo, l.typeText, l.amount]))}><Icon.Download /> Xuất CSV</button>
          </div>
          <div className="row">
            {s.status === 0 && <button className="btn sm" onClick={() => act(1)}>Gửi đối tác xác nhận</button>}
            {s.status === 1 && (
              <>
                <input placeholder="Lý do nếu khiếu nại..." value={note} onChange={e => setNote(e.target.value)} style={{ width: 170 }} />
                <button className="btn danger sm" onClick={() => act(3, note || 'Cần rà soát lại chứng từ')}>Khiếu nại</button>
                <button className="btn success sm" onClick={() => act(2)}>Xác nhận khớp</button>
              </>
            )}
            {s.status === 3 && (
              <>
                <button className="btn ghost sm" onClick={() => act(1)}>Gửi lại đối tác</button>
                <button className="btn sm" onClick={() => act(4)}>Chốt xử lý</button>
              </>
            )}
            {s.status === 2 && <button className="btn sm" onClick={() => act(4)}>Chốt bảng đối soát</button>}
          </div>
        </>
      }
    >
      <Flash msg={msg} />
      <div className="stepper">
        {steps.map((lbl, idx) => {
          const done = idx < curIdx
          const active = idx === curIdx
          const isErr = s.status === 3 && idx === 2
          return (
            <div className={`step-node ${done ? 'done' : ''} ${active ? 'active' : ''} ${isErr ? 'err' : ''}`} key={idx}>
              <div className="step-dot">{done ? '✓' : idx + 1}</div>
              <div className="step-label">{lbl}</div>
              {idx < steps.length - 1 && <div className="step-line" />}
            </div>
          )
        })}
      </div>

      <div className="dl">
        <div className="dl-item"><span className="k">Dư đầu kỳ</span><span className="v tnum">{fmtMoney(s.openingBalance)}</span></div>
        <div className="dl-item"><span className="k">Phát sinh nợ</span><span className="v tnum" style={{ color: 'var(--err)' }}>{fmtMoney(s.totalDebit)}</span></div>
        <div className="dl-item"><span className="k">Phát sinh có</span><span className="v tnum" style={{ color: 'var(--ok)' }}>{fmtMoney(s.totalCredit)}</span></div>
        <div className="dl-item"><span className="k">Số dư cuối kỳ</span><span className="v tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(s.closingBalance)}</span></div>
      </div>

      {s.disputeNote && <div className="flash err">Ghi chú khiếu nại: {s.disputeNote}</div>}

      <div className="section-h"><span>Chi tiết chứng từ đã đóng băng ({s.lines.length} dòng)</span></div>
      <div className="table-wrap">
        <table>
          <thead><tr><th>Ngày</th><th>Chứng từ</th><th>Loại</th><th className="right">Số tiền</th></tr></thead>
          <tbody>
            {s.lines.map((l, i) => (
              <tr key={i}>
                <td>{fmtDate(l.entryDate)}</td>
                <td className="mono">{l.docNo || '—'}</td>
                <td style={{ color: l.type === 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 600 }}>{l.typeText}</td>
                <td className="right tnum" style={{ fontWeight: 600 }}>{fmtMoney(l.amount)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Drawer>
  )
}

function PartnerForm({ onClose, onSaved }) {
  const [f, setF] = useState({ name: '', code: '', phone: '', openingBalance: 0 })
  const [err, setErr] = useState('')
  const up = (k, v) => setF({ ...f, [k]: v })
  const save = async () => {
    try {
      if (!f.name.trim()) { setErr('Vui lòng nhập tên đối tác.'); return }
      await api.createPartner({ ...f, openingBalance: Number(f.openingBalance) || 0 })
      onSaved('Đã thêm đối tác mới vào danh bạ công nợ.')
    } catch (e) { setErr(e.message) }
  }
  return (
    <Modal title="Thêm đối tác / đại lý mới" onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="row" style={{ marginBottom: 10 }}>
        <div style={{ flex: 2 }}><label>Tên đối tác *</label><input placeholder="VD: Đại lý Đông Anh" value={f.name} onChange={e => up('name', e.target.value)} /></div>
        <div style={{ flex: 1 }}><label>Mã đối tác</label><input placeholder="Tự sinh nếu trống" value={f.code} onChange={e => up('code', e.target.value)} /></div>
      </div>
      <div className="row" style={{ marginBottom: 14 }}>
        <div style={{ flex: 1 }}><label>Số điện thoại</label><input placeholder="09xx..." value={f.phone} onChange={e => up('phone', e.target.value)} /></div>
        <div style={{ flex: 1 }}><label>Dư nợ đầu kỳ (VND)</label><input type="number" value={f.openingBalance} onChange={e => up('openingBalance', e.target.value)} /></div>
      </div>
      <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
        <button className="btn gray sm" onClick={onClose}>Hủy</button>
        <button className="btn sm" onClick={save}>Lưu đối tác</button>
      </div>
    </Modal>
  )
}

function StatementForm({ initialPartnerId, onClose, onSaved }) {
  const [partners, setPartners] = useState([])
  const today = new Date().toISOString().slice(0, 10)
  const monthAgo = new Date(Date.now() - 120 * 86400000).toISOString().slice(0, 10)
  const [f, setF] = useState({ partnerId: initialPartnerId || '', from: monthAgo, to: today })
  const [err, setErr] = useState('')
  useEffect(() => {
    api.partners().then(r => {
      setPartners(r.data)
      if (!initialPartnerId && r.data[0]) setF(s => ({ ...s, partnerId: r.data[0].id }))
    })
  }, [initialPartnerId])
  const save = async () => {
    try {
      if (!f.partnerId) { setErr('Vui lòng chọn đối tác.'); return }
      await api.createStatement({ partnerId: Number(f.partnerId), from: f.from || null, to: f.to || null })
      onSaved('Đã lập bảng đối soát và đóng băng các bút toán trong kỳ.')
    } catch (e) { setErr(e.message) }
  }
  return (
    <Modal title="Lập bảng đối soát công nợ" onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div style={{ marginBottom: 10 }}>
        <label>Đối tác đối soát *</label>
        <select value={f.partnerId} onChange={e => setF({ ...f, partnerId: e.target.value })}>
          {partners.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name} (Nợ: {fmtMoney(p.balance)})</option>)}
        </select>
      </div>
      <div className="row" style={{ marginBottom: 14 }}>
        <div style={{ flex: 1 }}><label>Từ ngày</label><input type="date" value={f.from} onChange={e => setF({ ...f, from: e.target.value })} /></div>
        <div style={{ flex: 1 }}><label>Đến ngày</label><input type="date" value={f.to} onChange={e => setF({ ...f, to: e.target.value })} /></div>
      </div>
      <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
        <button className="btn gray sm" onClick={onClose}>Hủy</button>
        <button className="btn sm" onClick={save}>Lập bảng &amp; Đóng băng bút toán</button>
      </div>
    </Modal>
  )
}

function Dashboard({ onOpenPartner, onNewStatement }) {
  const [d, setD] = useState(null)
  useEffect(() => { api.dashboard().then(r => setD(r.data)) }, [])
  if (!d) return <div className="card"><p className="muted">Đang tải dữ liệu công nợ...</p></div>
  return (
    <>
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tổng phải thu</span><span className="kpi-icon"><Icon.Scale /></span></div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(d.totalReceivable)}</div>
          <div className="kpi-sub"><span>Dư nợ toàn hệ thống</span><span className="badge primary">Theo dõi</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Số đối tác</span><span className="kpi-icon"><Icon.Users /></span></div>
          <div className="kpi-val">{d.partnerCount}</div>
          <div className="kpi-sub"><span>Đang hoạt động</span><span className="delta-up">Đồng bộ</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Đối tác quá hạn</span><span className="kpi-icon"><Icon.CheckDoc /></span></div>
          <div className="kpi-val" style={{ color: d.overdueCount > 0 ? 'var(--err)' : 'var(--ok)' }}>{d.overdueCount}</div>
          <div className="kpi-sub"><span>Cần đôn đốc thu hồi</span><span className="delta-warn">Tuổi nợ FIFO</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Bảng chờ xác nhận</span><span className="kpi-icon"><Icon.CheckDoc /></span></div>
          <div className="kpi-val">{d.pendingStatements}</div>
          <div className="kpi-sub"><span>Đã gửi / Khiếu nại</span><span className="badge secondary">Quy trình</span></div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Phân tích tuổi nợ toàn hệ thống (FIFO)</h2>
            <button className="btn sm" onClick={onNewStatement}><Icon.Plus /> Lập bảng đối soát</button>
          </div>
          <AgingBars a={d.aging} />
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Top đối tác dư nợ cao</h2>
            <span className="muted">Nhấn vào dòng để xem sổ cái</span>
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Đối tác</th><th className="right">Dư nợ</th><th className="right">Quá hạn</th></tr></thead>
              <tbody>
                {d.top.map((t, i) => (
                  <tr key={i} className="clickable" onClick={() => t.id && onOpenPartner(t.id)}>
                    <td style={{ fontWeight: 600 }}>{t.partner}</td>
                    <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(t.balance)}</td>
                    <td className="right tnum" style={{ color: t.overdue > 0 ? 'var(--err)' : 'var(--muted)', fontWeight: 600 }}>{fmtMoney(t.overdue)}</td>
                  </tr>
                ))}
                {d.top.length === 0 && <tr><td colSpan={3} className="muted center" style={{ padding: 20 }}>Chưa có dư nợ phát sinh.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>
      </div>
    </>
  )
}

function Partners({ refreshKey, onOpenPartner, onNewPartner }) {
  const [rows, setRows] = useState([])
  const [q, setQ] = useState('')
  const load = () => api.partners(q).then(r => setRows(r.data))
  useEffect(() => { load() }, [refreshKey])
  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Danh bạ đối tác &amp; Công nợ</h2>
          <div className="muted">Nhấn vào bất kỳ đối tác để xem tuổi nợ FIFO và ghi phát sinh</div>
        </div>
        <div className="row">
          <input style={{ width: 220 }} placeholder="Tìm tên hoặc mã đối tác..." value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load()} />
          <button className="btn ghost sm" onClick={load}>Tìm kiếm</button>
          <a className="btn ghost sm" href={api.exportExcelUrl()}>Xuất Excel (.xlsx)</a>
          <a className="btn ghost sm" href={api.exportPdfUrl()} target="_blank" rel="noreferrer">In / Tải PDF</a>
          <button className="btn sm" onClick={onNewPartner}><Icon.Plus /> Thêm đối tác</button>
        </div>
      </div>
      <div className="table-wrap">
        <table>
          <thead><tr><th>Mã</th><th>Tên đối tác</th><th>SĐT</th><th className="right">Dư nợ hiện tại</th><th className="right">Nợ quá hạn</th><th className="right">Biên bản</th></tr></thead>
          <tbody>
            {rows.map(p => (
              <tr key={p.id} className="clickable" onClick={() => onOpenPartner(p.id)}>
                <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{p.code}</td>
                <td style={{ fontWeight: 600 }}>{p.name}</td>
                <td className="muted">{p.phone || '—'}</td>
                <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(p.balance)}</td>
                <td className="right tnum" style={{ color: p.overdue > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 600 }}>{fmtMoney(p.overdue)}</td>
                <td className="right" onClick={e => e.stopPropagation()}><a className="btn xs ghost" href={api.exportPdfUrl({ partnerId: p.id })} target="_blank" rel="noreferrer">In / Tải PDF</a></td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={6} className="muted center" style={{ padding: 24 }}>Không tìm thấy đối tác phù hợp.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  )
}

function Statements({ refreshKey, onOpenStatement, onNewStatement }) {
  const [rows, setRows] = useState([])
  const [status, setStatus] = useState('')
  const load = () => api.statements(status === '' ? null : Number(status)).then(r => setRows(r.data))
  useEffect(() => { load() }, [status, refreshKey])
  return (
    <div className="card">
      <div className="card-header">
        <div>
          <h2 className="card-title">Quản lý bảng đối soát công nợ</h2>
          <div className="muted">Nhấn vào bảng đối soát để xem chứng từ đóng băng &amp; xử lý trạng thái</div>
        </div>
        <div className="row">
          <select style={{ width: 180 }} value={status} onChange={e => setStatus(e.target.value)}>
            <option value="">Tất cả trạng thái</option>
            {SSTATUS.map((s, i) => <option key={i} value={i}>{s}</option>)}
          </select>
          <a className="btn ghost sm" href={api.exportExcelUrl()}>Xuất Excel (.xlsx)</a>
          <a className="btn ghost sm" href={api.exportPdfUrl()} target="_blank" rel="noreferrer">In / Tải PDF</a>
          <button className="btn sm" onClick={onNewStatement}><Icon.Plus /> Lập bảng đối soát</button>
        </div>
      </div>
      <div className="table-wrap">
        <table>
          <thead><tr><th>Số bảng</th><th>Đối tác</th><th>Kỳ đối soát</th><th className="right">Đầu kỳ</th><th className="right">Nợ</th><th className="right">Có</th><th className="right">Cuối kỳ</th><th>Trạng thái</th><th className="right">Biên bản</th></tr></thead>
          <tbody>
            {rows.map(s => (
              <tr key={s.id} className="clickable" onClick={() => onOpenStatement(s.id)}>
                <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{s.no}</td>
                <td style={{ fontWeight: 600 }}>{s.partner}</td>
                <td className="muted">{fmtDate(s.fromDate)} – {fmtDate(s.toDate)}</td>
                <td className="right tnum">{fmtMoney(s.openingBalance)}</td>
                <td className="right tnum">{fmtMoney(s.totalDebit)}</td>
                <td className="right tnum">{fmtMoney(s.totalCredit)}</td>
                <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(s.closingBalance)}</td>
                <td><Badge text={s.statusText} css={s.statusCss} /></td>
                <td className="right" onClick={e => e.stopPropagation()}><a className="btn xs ghost" href={api.exportPdfUrl({ statementId: s.id })} target="_blank" rel="noreferrer">In / Tải PDF</a></td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={9} className="muted center" style={{ padding: 24 }}>Chưa có bảng đối soát nào.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  )
}

function Layout({ children }) {
  const location = useLocation()
  const navigate = useNavigate()
  const [collapsed, setCollapsed] = useState(false)
  const [subFilter, setSubFilter] = useState('')
  const [cmdOpen, setCmdOpen] = useState(false)
  const [cmdQ, setCmdQ] = useState('')

  useEffect(() => {
    const onKey = e => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); setCmdOpen(v => !v) }
      if (e.key === 'Escape') setCmdOpen(false)
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  const activeModule = location.pathname.startsWith('/partners') ? MODULES[1]
    : location.pathname.startsWith('/statements') ? MODULES[2] : MODULES[0]

  const allCommands = [
    { label: 'Tổng quan công nợ & Tuổi nợ', group: 'Tổng quan', to: '/' },
    { label: 'Danh bạ đối tác & Công nợ', group: 'Đối tác', to: '/partners' },
    { label: 'Danh sách bảng đối soát', group: 'Đối soát', to: '/statements' }
  ]

  return (
    <div className="vc-shell">
      <header className="vc-topbar">
        <NavLink to="/" className="vc-brand">
          <div className="vc-brand-mark"><Icon.Scale /></div>
          <div>
            <div className="vc-brand-name">MiniReconcile</div>
            <div className="vc-brand-sub">Đối soát Công nợ &amp; Tuổi nợ</div>
          </div>
        </NavLink>
        <nav className="vc-top-tabs" aria-label="Phân hệ chính">
          {MODULES.map(m => {
            const MIcon = m.icon
            return (
              <NavLink key={m.key} to={m.to} className={`vc-top-tab ${activeModule.key === m.key ? 'active' : ''}`}>
                <MIcon /> <span>{m.label}</span>
              </NavLink>
            )
          })}
        </nav>
        <div className="vc-top-right">
          <button className="vc-top-btn" onClick={() => setCmdOpen(true)}><Icon.Search /> <span>Tìm nhanh</span> <span className="vc-kbd">Ctrl+K</span></button>
          <a className="vc-top-btn" href="https://minisso.onrender.com/portal" target="_blank" rel="noreferrer">Portal <Icon.External /></a>
        </div>
      </header>

      <div className="vc-body">
        <aside className={`vc-sidebar ${collapsed ? 'collapsed' : ''}`}>
          <div className="vc-sidebar-head">
            <span className="vc-sidebar-title">{activeModule.label}</span>
            <button className="vc-collapse-btn" onClick={() => setCollapsed(v => !v)} aria-label="Thu gọn menu"><Icon.Menu /></button>
          </div>
          <div className="vc-sidebar-search"><input placeholder="Lọc chức năng..." value={subFilter} onChange={e => setSubFilter(e.target.value)} /></div>
          <div className="vc-subnav">
            {activeModule.items.filter(it => it.label.toLowerCase().includes(subFilter.trim().toLowerCase())).map((it, idx) =>
              it.to ? (
                <NavLink key={idx} to={it.to} end={it.to === '/'} className={({ isActive }) => `vc-sublink ${isActive ? 'active' : ''}`}>
                  <Icon.CheckDoc /> <span>{it.label}</span>
                </NavLink>
              ) : (
                <button key={idx} className="vc-sublink" onClick={() => children.onTrigger(it.action)}>
                  <Icon.Plus /> <span>{it.label}</span>
                </button>
              )
            )}
          </div>
          <div className="vc-sidebar-foot"><span>Phân hệ Công nợ</span><span className="badge primary">FIFO</span></div>
        </aside>

        <main className="vc-main">
          <div className="vc-subbar">
            <div className="breadcrumb"><span>{activeModule.label}</span><span>/</span><strong>{allCommands.find(c => c.to === location.pathname)?.label || activeModule.label}</strong></div>
            <div className="row">
              <a className="btn ghost sm" href={api.exportExcelUrl()}>Xuất Excel (.xlsx)</a>
              <a className="btn ghost sm" href={api.exportPdfUrl()} target="_blank" rel="noreferrer">In / Tải PDF</a>
              <button className="btn ghost sm" onClick={() => children.onTrigger('newPartner')}>+ Thêm đối tác</button>
              <button className="btn sm" onClick={() => children.onTrigger('newStatement')}><Icon.Plus /> Lập bảng đối soát</button>
            </div>
          </div>
          <div className="content-body">{children.content}</div>
        </main>
      </div>

      {cmdOpen && (
        <div className="modal-bg" onClick={() => setCmdOpen(false)}>
          <div className="modal cmd-modal" onClick={e => e.stopPropagation()}>
            <input className="cmd-input" autoFocus placeholder="Tìm nhanh màn hình..." value={cmdQ} onChange={e => setCmdQ(e.target.value)} />
            <div className="cmd-list">
              {allCommands.filter(c => c.label.toLowerCase().includes(cmdQ.toLowerCase())).map((c, i) => (
                <button key={i} className="cmd-item" onClick={() => { navigate(c.to); setCmdOpen(false); setCmdQ('') }}>
                  <span>{c.label}</span><span className="badge secondary">{c.group}</span>
                </button>
              ))}
            </div>
          </div>
        </div>
      )}
    </div>
  )
}

export default function App() {
  const [openPartnerId, setOpenPartnerId] = useState(null)
  const [openStmtId, setOpenStmtId] = useState(null)
  const [showPartnerForm, setShowPartnerForm] = useState(false)
  const [stmtPartnerInit, setStmtPartnerInit] = useState(null)
  const [showStmtForm, setShowStmtForm] = useState(false)
  const [refreshKey, setRefreshKey] = useState(0)
  const [flash, setFlash] = useState(null)

  const notify = (text) => { setFlash({ ok: true, text }); setRefreshKey(k => k + 1); setTimeout(() => setFlash(null), 4000) }
  const trigger = (action) => {
    if (action === 'newPartner') setShowPartnerForm(true)
    if (action === 'newStatement') { setStmtPartnerInit(null); setShowStmtForm(true) }
  }

  const content = (
    <>
      <Flash msg={flash} />
      <Routes>
        <Route path="/" element={<Dashboard key={refreshKey} onOpenPartner={setOpenPartnerId} onNewStatement={() => trigger('newStatement')} />} />
        <Route path="/partners" element={<Partners refreshKey={refreshKey} onOpenPartner={setOpenPartnerId} onNewPartner={() => setShowPartnerForm(true)} />} />
        <Route path="/statements" element={<Statements refreshKey={refreshKey} onOpenStatement={setOpenStmtId} onNewStatement={() => trigger('newStatement')} />} />
      </Routes>
    </>
  )

  return (
    <>
      <Layout>{{ content, onTrigger: trigger }}</Layout>
      {openPartnerId && <PartnerDrawer id={openPartnerId} onClose={() => setOpenPartnerId(null)} onChanged={() => setRefreshKey(k => k + 1)} onOpenCreateStatement={pid => { setOpenPartnerId(null); setStmtPartnerInit(pid); setShowStmtForm(true) }} />}
      {openStmtId && <StatementDrawer id={openStmtId} onClose={() => setOpenStmtId(null)} onChanged={() => setRefreshKey(k => k + 1)} />}
      {showPartnerForm && <PartnerForm onClose={() => setShowPartnerForm(false)} onSaved={m => { setShowPartnerForm(false); notify(m) }} />}
      {showStmtForm && <StatementForm initialPartnerId={stmtPartnerInit} onClose={() => setShowStmtForm(false)} onSaved={m => { setShowStmtForm(false); notify(m) }} />}
    </>
  )
}
