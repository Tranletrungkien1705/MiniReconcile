import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDate, fmtMoney, PARTNER_TYPES, SSTATUS, num } from '../api'
import { AgingBars, Badge, Drawer, Field, Flash, Icon, Modal, Pager } from '../components/Ui'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'
import './reconcile-statement-ledger.css'

const MEDIA_SPLIT_RX = /(?:\r?\n|;\s*(?=https?:|data:|\/)|(?<!base64),\s*(?=https?:|data:|\/))/i

function splitMediaUrls(raw) {
  if (!raw) return []
  return String(raw).split(MEDIA_SPLIT_RX).map(x => x.trim()).filter(Boolean)
}

function buildPartnerSvgDataUrl(code = 'DT', name = 'Đối tác') {
  const safeCode = String(code || 'DT').replace(/[<>&"']/g, '').slice(0, 14)
  const safeName = String(name || safeCode).replace(/[<>&"']/g, '').slice(0, 22)
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="160" height="100" viewBox="0 0 160 100"><defs><linearGradient id="pg" x1="0" y1="0" x2="1" y2="1"><stop offset="0%" stop-color="#0f766e"/><stop offset="100%" stop-color="#0f172a"/></linearGradient></defs><rect width="160" height="100" rx="12" fill="url(#pg)"/><text x="14" y="34" font-family="monospace" font-size="11" font-weight="700" fill="#a7f3d0">${safeCode}</text><text x="14" y="64" font-family="sans-serif" font-size="12" font-weight="700" fill="#ffffff">${safeName}</text></svg>`
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`
}

function readMediaFileDataUrl(file) {
  return new Promise((resolve, reject) => {
    const r = new FileReader()
    r.onload = () => resolve(String(r.result || ''))
    r.onerror = () => reject(new Error('Không đọc được tệp.'))
    r.readAsDataURL(file)
  })
}

export function PartnersPage({ refreshKey, onOpenPartner, onChanged }) {
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [q, setQ] = useState('')
  const [type, setType] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [editing, setEditing] = useState(null)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    try {
      const r = await api.partners({ q, type, page: p, pageSize: ps })
      setData(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  useEffect(() => { load(page, pageSize) }, [page, pageSize, type, refreshKey])

  const remove = async (e, id, name) => {
    e.stopPropagation()
    if (!confirm(`Xóa đối tác ${name}?`)) return
    try {
      const r = await api.deletePartner(id)
      setMsg({ ok: true, text: r.data.msg })
      load(); onChanged?.()
    } catch (err) { setMsg({ ok: false, text: err.message }) }
  }

  const rows = data.items || []
  const partnersExport = useMemo(() => ({
    title: 'Danh bạ Đối tác & Công nợ AR/AP',
    fileNameBase: 'MiniReconcile-DoiTac-CongNo',
    onExportExcel: () => api.exportTableExcel({
      title: 'Danh bạ Đối tác & Công nợ AR/AP',
      fileName: 'MiniReconcile-DoiTac-CongNo.xlsx',
      headers: ['Mã ĐT', 'Tên đối tác', 'Phân loại', 'Hướng', 'MST', 'SĐT', 'Dư AR hiện tại', 'Quá hạn', 'Trạng thái'],
      rows: rows.map(p => [p.code, p.name, p.partnerType, p.direction, p.taxCode || '', p.phone || '', p.balance || 0, p.overdue || 0, p.status])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: 'DANH BẠ ĐỐI TÁC & CÔNG NỢ AR/AP',
      fileName: 'MiniReconcile-DoiTac-CongNo.pdf',
      headers: ['Mã ĐT', 'Tên đối tác', 'Phân loại', 'MST / SĐT', 'Dư AR hiện tại', 'Quá hạn', 'Trạng thái'],
      rows: rows.map(p => [p.code, p.name, `${p.partnerType} · ${p.direction}`, `${p.taxCode || '—'} · ${p.phone || '—'}`, fmtMoney(p.balance), fmtMoney(p.overdue), p.status])
    })
  }), [rows])
  useVinaPageExport(partnersExport, [partnersExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Danh bạ Đối tác &amp; Sổ cái Công nợ (AR/AP)</h1>
            <div className="muted">Hỗ trợ đầy đủ CRUD đối tác, thông tin MST/Tài khoản NH, phân loại AR/AP và ghi bút toán sổ cái</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm" onClick={() => setEditing({ name: '', code: '', partnerType: 'Dealer', direction: 0, taxCode: '', phone: '', email: '', address: '', paymentTermDays: 30, creditLimit: 0, openingBalance: 0, openingApBalance: 0, bankAccountNo: '', bankName: '', status: 'Active' })}><Icon name="plus" size={14} /> Thêm đối tác</button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ maxWidth: 280 }}>
            <label>Tìm tên, mã đối tác hoặc MST</label>
            <input placeholder="VD: DL-HYD, Shopee, 010..." value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && (setPage(1), load(1, pageSize))} />
          </div>
          <div className="f-item" style={{ maxWidth: 180 }}>
            <label>Loại đối tác</label>
            <select value={type} onChange={e => { setType(e.target.value); setPage(1) }}>
              <option value="">— Tất cả —</option>
              {PARTNER_TYPES.map(t => <option key={t} value={t}>{t}</option>)}
            </select>
          </div>
          <button type="button" className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}><Icon name="search" size={14} /> Tìm kiếm</button>
        </div>

        <div className="table-wrap">
          <table data-no-row-detail="true">
            <thead>
              <tr><th>Mã</th><th>Tên đối tác</th><th>Phân loại</th><th>MST / SĐT</th><th className="right">Dư AR hiện tại</th><th className="right">Quá hạn</th><th>Trạng thái</th><th className="right">Thao tác</th></tr>
            </thead>
            <tbody>
              {rows.map(p => (
                <tr key={p.id} className="clickable" data-no-row-detail="true" onClick={() => onOpenPartner(p.id)}>
                  <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{p.code}</td>
                  <td>
                    <div className="row" style={{ gap: 8, alignItems: 'center' }}>
                      <img
                        src={p.logoUrl || p.avatarUrl || buildPartnerSvgDataUrl(p.code, p.name)}
                        alt={p.name}
                        style={{ width: 42, height: 28, objectFit: 'cover', borderRadius: 6, border: '1px solid var(--border)', flexShrink: 0 }}
                        onError={e => {
                          const fb = buildPartnerSvgDataUrl(p.code, p.name)
                          if (e.currentTarget.src !== fb) e.currentTarget.src = fb
                        }}
                      />
                      <div>
                        <div className="cell-ellipsis" style={{ fontWeight: 600 }}>{p.name}</div>
                        <div className="muted">{p.email || '—'}</div>
                      </div>
                    </div>
                  </td>
                  <td><Badge text={`${p.partnerType} · ${p.direction}`} css="primary" /></td>
                  <td className="muted mono">{p.taxCode || '—'} · {p.phone || '—'}</td>
                  <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(p.balance)}</td>
                  <td className="right tnum" style={{ color: p.overdue > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 600 }}>{fmtMoney(p.overdue)}</td>
                  <td><Badge text={p.status} css={p.status === 'CreditHold' ? 'danger' : p.status === 'Active' ? 'success' : 'secondary'} /></td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="row" style={{ justifyContent: 'flex-end', gap: 4 }}>
                      <button type="button" className="btn ghost xs" title="PDF" onClick={() => api.exportPdf({ partnerId: p.id })}>PDF</button>
                      <button type="button" className="btn gray xs" title="Sửa" onClick={() => setEditing({ ...p, direction: p.direction === 'AP' ? 1 : p.direction === 'Both' ? 2 : 0 })}><Icon name="edit" size={12} /></button>
                      <button type="button" className="btn gray xs" title="Xóa" onClick={e => remove(e, p.id, p.name)}><Icon name="trash" size={12} /></button>
                    </div>
                  </td>
                </tr>
              ))}
              {rows.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Không tìm thấy đối tác phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {editing && (
        <PartnerFormModal initial={editing} onClose={() => setEditing(null)} onSaved={m => { setEditing(null); setMsg({ ok: true, text: m }); load(); onChanged?.() }} />
      )}
    </>
  )
}

export function PartnerFormModal({ initial, onClose, onSaved }) {
  const [f, setF] = useState(initial || { name: '', code: '', partnerType: 'Dealer', direction: 0, taxCode: '', phone: '', email: '', address: '', paymentTermDays: 30, creditLimit: 0, openingBalance: 0, openingApBalance: 0, bankAccountNo: '', bankName: '', status: 'Active' })
  const [err, setErr] = useState('')
  const up = (k, v) => setF({ ...f, [k]: v })

  const save = async () => {
    try {
      if (!f.name.trim()) { setErr('Vui lòng nhập tên đối tác.'); return }
      const payload = {
        ...f,
        direction: Number(f.direction) || 0,
        paymentTermDays: num(f.paymentTermDays, 30),
        creditLimit: Number(f.creditLimit) || 0,
        openingBalance: Number(f.openingBalance) || 0,
        openingApBalance: Number(f.openingApBalance) || 0
      }
      const r = f.id ? await api.updatePartner(f.id, payload) : await api.createPartner(payload)
      onSaved(r.data.msg || 'Đã lưu hồ sơ đối tác.')
    } catch (e) { setErr(e.message) }
  }

  return (
    <Modal title={f.id ? `Sửa hồ sơ đối tác ${f.code}` : 'Thêm đối tác công nợ mới'} wide onClose={onClose} footer={
      <><button type="button" className="btn gray sm" onClick={onClose}>Hủy</button><button type="button" className="btn sm" onClick={save}>Lưu đối tác</button></>
    }>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div className="form-grid">
        <Field label="Tên đối tác *"><input placeholder="VD: Đại lý Đông Anh" value={f.name} onChange={e => up('name', e.target.value)} /></Field>
        <Field label="Mã đối tác"><input placeholder="Tự sinh nếu trống" value={f.code} onChange={e => up('code', e.target.value)} /></Field>
        <Field label="Phân loại"><select value={f.partnerType} onChange={e => up('partnerType', e.target.value)}>{PARTNER_TYPES.map(t => <option key={t} value={t}>{t}</option>)}</select></Field>
        <Field label="Hướng công nợ"><select value={f.direction} onChange={e => up('direction', e.target.value)}><option value={0}>AR — Phải thu (131)</option><option value={1}>AP — Phải trả (331)</option><option value={2}>Both — 2 chiều (AR &amp; AP)</option></select></Field>
        <Field label="Mã số thuế (MST)"><input value={f.taxCode || ''} onChange={e => up('taxCode', e.target.value)} /></Field>
        <Field label="Số điện thoại"><input value={f.phone || ''} onChange={e => up('phone', e.target.value)} /></Field>
        <Field label="Email đối chiếu"><input type="email" value={f.email || ''} onChange={e => up('email', e.target.value)} /></Field>
        <Field label="Hạn thanh toán (ngày)"><input type="number" value={f.paymentTermDays} onChange={e => up('paymentTermDays', e.target.value)} /></Field>
        <Field label="Dư nợ AR đầu kỳ (VND)"><input type="number" value={f.openingBalance} onChange={e => up('openingBalance', e.target.value)} /></Field>
        <Field label="Dư nợ AP đầu kỳ (VND)"><input type="number" value={f.openingApBalance || 0} onChange={e => up('openingApBalance', e.target.value)} /></Field>
        <Field label="Hạn mức tín dụng"><input type="number" value={f.creditLimit || 0} onChange={e => up('creditLimit', e.target.value)} /></Field>
        <Field label="Trạng thái"><select value={f.status || 'Active'} onChange={e => up('status', e.target.value)}><option value="Active">Đang hoạt động</option><option value="CreditHold">Tạm giữ tín dụng</option><option value="Inactive">Ngừng hoạt động</option></select></Field>
        <Field label="Số TK Ngân hàng"><input value={f.bankAccountNo || ''} onChange={e => up('bankAccountNo', e.target.value)} /></Field>
        <Field label="Ngân hàng"><input value={f.bankName || ''} onChange={e => up('bankName', e.target.value)} /></Field>
        <div style={{ gridColumn: '1 / -1' }}><Field label="Địa chỉ"><input value={f.address || ''} onChange={e => up('address', e.target.value)} /></Field></div>
      </div>
    </Modal>
  )
}

export function PartnerDrawer({ id, onClose, onChanged, onOpenCreateStatement }) {
  const [p, setP] = useState(null)
  const [msg, setMsg] = useState(null)
  const [e, setE] = useState({ entryDate: new Date().toISOString().slice(0, 10), docNo: '', type: 0, direction: 0, amount: '', dueDate: '', note: '', channelCode: 'ERP' })
  const [editEntry, setEditEntry] = useState(null)
  const [mediaDoc, setMediaDoc] = useState({ imageUrl: '', videoUrl: '', pdfUrl: '' })
  const saveMedia = async (next) => {
    try { const r = await api.savePartnerMedia(id, next); setMsg({ ok: true, text: r.data.msg }) } catch (er) { setMsg({ ok: false, text: er.message }); load() }
  }
  const pickMedia = async (k, ev) => {
    const f = ev.target.files?.[0]; ev.target.value = ''
    if (!f) return
    if (f.size > 5 * 1024 * 1024) { setMsg({ ok: false, text: 'Tệp tối đa 5 MB.' }); return }
    try { const next = { ...mediaDoc, [k]: await readMediaFileDataUrl(f) }; setMediaDoc(next); await saveMedia(next) } catch (er) { setMsg({ ok: false, text: er.message }) }
  }
  const updateMediaDoc = (k, v) => setMediaDoc(prev => ({ ...prev, [k]: v }))
  const load = () => api.partner(id).then(r => {
    setP(r.data)
    const { imageUrl, videoUrl, pdfUrl } = r.data; const server = { imageUrl: imageUrl || '', videoUrl: videoUrl || '', pdfUrl: pdfUrl || '' }
    let old = null // bản cũ chỉ nằm trong trình duyệt này: đưa lên máy chủ một lần
    try { old = JSON.parse(localStorage.getItem(`mr_partner_media_${id}`)) } catch { /* dữ liệu cũ hỏng thì bỏ qua */ }
    if (old && !imageUrl && !videoUrl && !pdfUrl && (old.imageUrl || old.videoUrl || old.pdfUrl)) {
      setMediaDoc(old); api.savePartnerMedia(id, old).then(() => localStorage.removeItem(`mr_partner_media_${id}`)).catch(er => setMsg({ ok: false, text: er.message }))
    } else setMediaDoc(server)
  }).catch(er => setMsg({ ok: false, text: er.message }))
  useEffect(() => { load() }, [id])
  const flash = (ok, text) => { setMsg({ ok, text }); setTimeout(() => setMsg(null), 3500) }

  const saveEntry = async () => {
    try {
      const target = editEntry || e
      const payload = { ...target, type: Number(target.type), direction: Number(target.direction) || 0, amount: Number(target.amount), dueDate: target.dueDate || null }
      const r = editEntry ? await api.updateEntry(editEntry.id, payload) : await api.addEntry(id, payload)
      flash(true, r.data.msg)
      setEditEntry(null)
      setE({ entryDate: new Date().toISOString().slice(0, 10), docNo: '', type: 0, direction: 0, amount: '', dueDate: '', note: '', channelCode: 'ERP' })
      load(); onChanged()
    } catch (er) { flash(false, er.message) }
  }

  if (!p) return <Drawer title="Đang tải hồ sơ đối tác..." onClose={onClose}><p className="muted">Đang truy xuất công nợ...</p></Drawer>
  const form = editEntry || e
  const setForm = editEntry ? setEditEntry : setE

  return (
    <Drawer
      title={`${p.name} (${p.code})`}
      subtitle={`MST: ${p.taxCode || '—'} · SĐT: ${p.phone || '—'} · Email: ${p.email || '—'}`}
      badge={<Badge text={p.status} css={p.status === 'CreditHold' ? 'danger' : 'success'} />}
      onClose={onClose}
      footer={
        <>
          <div className="row">
            <button type="button" className="btn ghost sm" onClick={() => api.exportExcel()}>Xuất Excel (.xlsx)</button>
            <button type="button" className="btn ghost sm" onClick={() => api.exportPdf({ partnerId: p.id })}>In / Tải PDF</button>
            <button type="button" className="btn ghost sm" onClick={() => api.exportConfirmationLetterPdf({ partnerId: p.id })}>Thư Xác Nhận PDF</button>
          </div>
          <div className="row">
            <button type="button" className="btn ghost sm" onClick={async () => {
              try {
                const amt = Number(prompt(`Kiểm tra hạn mức cho đơn mới với ${p.code} (VND):`, '50000000')) || 0
                const cr = await api.creditCheck(p.code, amt)
                flash(cr.data.approved, cr.data.recommendation)
              } catch (er) { flash(false, er.message) }
            }}>Check Hạn mức</button>
            <button type="button" className="btn sm" onClick={() => onOpenCreateStatement(p.id)}>+ Lập bảng đối soát</button>
          </div>
        </>
      }
    >
      <Flash msg={msg} />
      <div className="row" style={{ gap: 12, alignItems: 'center', marginBottom: 12, padding: 10, borderRadius: 10, border: '1px solid var(--border)', background: '#f8fafc' }}>
        <img
          src={splitMediaUrls(mediaDoc.imageUrl)[0] || buildPartnerSvgDataUrl(p.code, p.name)}
          alt={p.name}
          style={{ width: 84, height: 54, objectFit: 'cover', borderRadius: 8, border: '1px solid var(--border)', flexShrink: 0 }}
          onError={e => {
            const fb = buildPartnerSvgDataUrl(p.code, p.name)
            if (e.currentTarget.src !== fb) e.currentTarget.src = fb
          }}
        />
        <div style={{ flex: 1, display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 8 }}>
          <Field label="Ảnh/Logo ĐT (URL / Tệp)">
            <input value={mediaDoc.imageUrl || ''} onChange={ev => updateMediaDoc('imageUrl', ev.target.value)} onBlur={() => saveMedia(mediaDoc)} placeholder="https://... hoặc data:image/..." />
            <input type="file" accept="image/*" style={{ marginTop: 4 }} onChange={ev => pickMedia('imageUrl', ev)} />
          </Field>
          <Field label="Video đối soát (URL / Tệp)">
            <input value={mediaDoc.videoUrl || ''} onChange={ev => updateMediaDoc('videoUrl', ev.target.value)} onBlur={() => saveMedia(mediaDoc)} placeholder="URL MP4/WebM..." />
            <input type="file" accept="video/mp4,video/webm,video/*" style={{ marginTop: 4 }} onChange={ev => pickMedia('videoUrl', ev)} />
            {mediaDoc.videoUrl && <video controls preload="metadata" src={mediaDoc.videoUrl} style={{ width: '100%', maxHeight: 90, borderRadius: 6, marginTop: 4, background: '#0f172a' }} />}
          </Field>
          <Field label="Hồ sơ PDF / Biên bản (URL / Tệp)">
            <input value={mediaDoc.pdfUrl || ''} onChange={ev => updateMediaDoc('pdfUrl', ev.target.value)} onBlur={() => saveMedia(mediaDoc)} placeholder="URL PDF..." />
            <input type="file" accept="application/pdf,.pdf" style={{ marginTop: 4 }} onChange={ev => pickMedia('pdfUrl', ev)} />
            {mediaDoc.pdfUrl && <a href={mediaDoc.pdfUrl} target="_blank" rel="noreferrer" className="btn ghost xs" style={{ marginTop: 4 }}>Mở PDF ↗</a>}
          </Field>
        </div>
      </div>
      <div className="dl">
        <div className="dl-item"><span className="k">Mã đối tác</span><span className="v mono">{p.code}</span></div>
        <div className="dl-item"><span className="k">Dư AR đầu kỳ</span><span className="v tnum">{fmtMoney(p.openingBalance)}</span></div>
        <div className="dl-item"><span className="k">Dư AR hiện tại</span><span className="v tnum" style={{ color: p.balance > 0 ? 'var(--err)' : 'var(--ok)' }}>{fmtMoney(p.balance)}</span></div>
        <div className="dl-item"><span className="k">Dư AP đầu kỳ</span><span className="v tnum">{fmtMoney(p.openingApBalance)}</span></div>
      </div>

      <div className="section-h"><span>Phân bổ tuổi nợ FIFO</span></div>
      <AgingBars a={p.aging} />

      <div className="section-h"><span>Sổ cái công nợ ({p.ledger.length} bút toán)</span></div>
      <div className="table-wrap" style={{ maxHeight: 240 }}>
        <table>
          <thead><tr><th>Ngày</th><th>Chứng từ</th><th>Loại</th><th className="right">Số tiền</th><th>Hạn TT</th><th className="right">Thao tác</th></tr></thead>
          <tbody>
            {p.ledger.map(l => (
              <tr key={l.id}>
                <td>{fmtDate(l.entryDate)}</td>
                <td><span className="mono">{l.docNo || '—'}</span> {l.frozen && <Badge text="Đóng băng" css="primary" />} {l.isReversal && <Badge text="Bút toán đảo" css="warning" />}</td>
                <td style={{ color: l.type === 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 600 }}>{l.typeText} ({l.directionText})</td>
                <td className="right tnum" style={{ fontWeight: 600 }}>{fmtMoney(l.amount)}</td>
                <td>{fmtDate(l.dueDate)}</td>
                <td className="right">
                  <div className="row" style={{ justifyContent: 'flex-end', gap: 3 }}>
                    {!l.isReversal && (
                      <button type="button" className="btn ghost xs" title="Đảo bút toán bất biến" onClick={async () => {
                        const rsn = prompt(`Lý do đảo chứng từ ${l.docNo}:`, 'Điều chỉnh sai sót số liệu')
                        if (rsn === null) return
                        try { const r = await api.reverseLedger(l.id, { actor: 'chief_acc', reason: rsn }); flash(true, r.data.msg); load(); onChanged() }
                        catch (er) { flash(false, er.message) }
                      }}>Đảo</button>
                    )}
                    {!l.frozen && (
                      <>
                        <button type="button" className="btn gray xs" title="Sửa" onClick={() => setEditEntry({ ...l, entryDate: String(l.entryDate).slice(0, 10), dueDate: l.dueDate ? String(l.dueDate).slice(0, 10) : '' })}><Icon name="edit" size={11} /></button>
                        <button type="button" className="btn gray xs" title="Xóa" onClick={async () => { try { const r = await api.deleteEntry(l.id); flash(true, r.data.msg); load(); onChanged() } catch (er) { flash(false, er.message) } }}><Icon name="trash" size={11} /></button>
                      </>
                    )}
                  </div>
                </td>
              </tr>
            ))}
            {p.ledger.length === 0 && <tr><td colSpan={6} className="muted center" style={{ padding: 18 }}>Chưa có phát sinh.</td></tr>}
          </tbody>
        </table>
      </div>

      <div className="card" style={{ background: 'var(--surface-subtle)', marginTop: 14, marginBottom: 0 }}>
        <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
          <strong>{editEntry ? `Sửa bút toán ${editEntry.docNo}` : 'Ghi phát sinh công nợ / thanh toán'}</strong>
          {editEntry && <button type="button" className="btn gray xs" onClick={() => setEditEntry(null)}>Hủy sửa</button>}
        </div>
        <div className="form-grid">
          <Field label="Ngày chứng từ"><input type="date" value={form.entryDate} onChange={ev => setForm({ ...form, entryDate: ev.target.value })} /></Field>
          <Field label="Số chứng từ"><input placeholder="HD-2026 / PT-01" value={form.docNo} onChange={ev => setForm({ ...form, docNo: ev.target.value })} /></Field>
          <Field label="Loại"><select value={form.type} onChange={ev => setForm({ ...form, type: ev.target.value })}><option value={0}>Ghi nợ (Hóa đơn)</option><option value={1}>Thanh toán (Phiếu thu)</option></select></Field>
          <Field label="Hướng"><select value={form.direction} onChange={ev => setForm({ ...form, direction: ev.target.value })}><option value={0}>AR (Phải thu)</option><option value={1}>AP (Phải trả)</option></select></Field>
          <Field label="Số tiền (VND)"><input type="number" placeholder="0" value={form.amount} onChange={ev => setForm({ ...form, amount: ev.target.value })} /></Field>
          <Field label="Hạn thanh toán"><input type="date" value={form.dueDate || ''} onChange={ev => setForm({ ...form, dueDate: ev.target.value })} /></Field>
          <div style={{ gridColumn: '1 / -1' }}><Field label="Diễn giải / Ghi chú"><input placeholder="Nội dung hóa đơn / phiếu thu..." value={form.note || ''} onChange={ev => setForm({ ...form, note: ev.target.value })} /></Field></div>
        </div>
        <div style={{ marginTop: 10, display: 'flex', justifyContent: 'flex-end' }}>
          <button type="button" className="btn sm" onClick={saveEntry} disabled={!Number(form.amount)}>{editEntry ? 'Cập nhật bút toán' : 'Ghi bút toán'}</button>
        </div>
      </div>
    </Drawer>
  )
}

export function StatementsPage({ refreshKey, onOpenStatement, onNewStatement, onChanged }) {
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [status, setStatus] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    try {
      const r = await api.statements({ status: status === '' ? '' : status, q, page: p, pageSize: ps })
      setData(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }
  useEffect(() => { load(page, pageSize) }, [status, page, pageSize, refreshKey])

  const rows = data.items || []
  const stmtsExport = useMemo(() => ({
    title: 'Quản lý Bảng Đối soát Công nợ Định kỳ',
    fileNameBase: 'MiniReconcile-BangDoiSoat',
    onExportExcel: () => api.exportTableExcel({
      title: 'Bảng Đối soát Công nợ Định kỳ',
      fileName: 'MiniReconcile-BangDoiSoat.xlsx',
      headers: ['Số bảng', 'Đối tác', 'Từ ngày', 'Đến ngày', 'Đầu kỳ', 'Phát sinh Nợ', 'Phát sinh Có', 'Cuối kỳ', 'Trạng thái'],
      rows: rows.map(s => [s.no, s.partner, fmtDate(s.fromDate), fmtDate(s.toDate), s.openingBalance || 0, s.totalDebit || 0, s.totalCredit || 0, s.closingBalance || 0, s.statusText])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: 'DANH SÁCH BẢNG ĐỐI SOÁT CÔNG NỢ ĐỊNH KỲ',
      fileName: 'MiniReconcile-BangDoiSoat.pdf',
      headers: ['Số bảng', 'Đối tác', 'Kỳ đối soát', 'Đầu kỳ', 'Nợ', 'Có', 'Cuối kỳ', 'Trạng thái'],
      rows: rows.map(s => [s.no, s.partner, `${fmtDate(s.fromDate)} - ${fmtDate(s.toDate)}`, fmtMoney(s.openingBalance), fmtMoney(s.totalDebit), fmtMoney(s.totalCredit), fmtMoney(s.closingBalance), s.statusText])
    })
  }), [rows])
  useVinaPageExport(stmtsExport, [stmtsExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card recon-stmt-ledger">
        <div className="card-header recon-stmt-head">
          <div>
            <h1 className="card-title">Quản lý Bảng Đối soát Công nợ Định kỳ</h1>
            <div className="muted">Nhấn vào bảng đối soát để xem chứng từ đóng băng, quy trình Draft → Sent → Confirmed/Disputed → Closed</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm" onClick={onNewStatement}><Icon name="plus" size={14} /> Lập bảng đối soát</button>
          </div>
        </div>

        <div className="filter-bar recon-stmt-filters">
          <div className="f-item" style={{ maxWidth: 260 }}>
            <label>Tìm theo số bảng hoặc đối tác</label>
            <input value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && (setPage(1), load(1, pageSize))} />
          </div>
          <div className="f-item" style={{ maxWidth: 190 }}>
            <label>Trạng thái</label>
            <select value={status} onChange={e => { setStatus(e.target.value); setPage(1) }}>
              <option value="">Tất cả trạng thái</option>
              {SSTATUS.map((s, i) => <option key={i} value={i}>{s}</option>)}
            </select>
          </div>
          <button type="button" className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}><Icon name="search" size={14} /> Lọc</button>
        </div>

        <div className="table-wrap recon-stmt-table">
          <table data-no-row-detail="true">
            <thead><tr><th>Số bảng</th><th>Đối tác</th><th>Kỳ đối soát</th><th className="right">Đầu kỳ</th><th className="right">Nợ</th><th className="right">Có</th><th className="right">Cuối kỳ</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
            <tbody>
              {rows.map(s => (
                <tr key={s.id} className="clickable" data-no-row-detail="true" onClick={() => onOpenStatement(s.id)}>
                  <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{s.no}</td>
                  <td className="cell-ellipsis" style={{ fontWeight: 600 }}>{s.partner}</td>
                  <td className="muted">{fmtDate(s.fromDate)} – {fmtDate(s.toDate)}</td>
                  <td className="right tnum">{fmtMoney(s.openingBalance)}</td>
                  <td className="right tnum">{fmtMoney(s.totalDebit)}</td>
                  <td className="right tnum">{fmtMoney(s.totalCredit)}</td>
                  <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(s.closingBalance)}</td>
                  <td><Badge text={s.statusText} css={s.statusCss} /></td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="row recon-stmt-actions" style={{ justifyContent: 'flex-end', gap: 4 }}>
                      <button type="button" className="btn ghost xs" onClick={() => api.exportPdf({ statementId: s.id })}>PDF</button>
                      <button type="button" className="btn ghost xs" title="Thư xác nhận số dư PDF" onClick={() => api.exportConfirmationLetterPdf({ statementId: s.id })}>Thư XN</button>
                      {s.status === 0 && (
                        <button type="button" className="btn gray xs" title="Xóa bảng Nháp" onClick={async () => {
                          if (!confirm(`Xóa bảng đối soát Nháp ${s.no}?`)) return
                          try { const r = await api.deleteStatement(s.id); setMsg({ ok: true, text: r.data.msg }); load(); onChanged?.() }
                          catch (e) { setMsg({ ok: false, text: e.message }) }
                        }}><Icon name="trash" size={12} /></button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
              {rows.length === 0 && <tr><td colSpan={9} className="muted center" style={{ padding: 24 }}>Chưa có bảng đối soát nào.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>
    </>
  )
}

export function StatementDrawer({ id, onClose, onChanged }) {
  const nav = useNavigate()
  const [s, setS] = useState(null)
  const [msg, setMsg] = useState(null)
  const [note, setNote] = useState('')
  const [portalTok, setPortalTok] = useState(null)
  const load = () => api.statement(id).then(r => setS(r.data))
  useEffect(() => { load() }, [id])
  const flash = (ok, text) => { setMsg({ ok, text }); setTimeout(() => setMsg(null), 4000) }
  const act = async (status, n) => {
    try {
      const r = await api.setStatus(id, status, n)
      flash(true, r.data.msg); load(); onChanged()
    } catch (e) { flash(false, e.message) }
  }
  const issueOtp = async () => {
    try {
      const r = await api.issuePortalToken(id, 'recon_ops')
      setPortalTok(r.data.data)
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
            <button type="button" className="btn ghost sm" onClick={() => api.exportExcel()}>Xuất Excel (.xlsx)</button>
            <button type="button" className="btn ghost sm" onClick={() => api.exportPdf({ statementId: s.id })}>In / Tải PDF</button>
            <button type="button" className="btn ghost sm" onClick={() => api.exportConfirmationLetterPdf({ statementId: s.id })}>Thư Xác Nhận PDF</button>
            <button type="button" className="btn ghost sm" onClick={issueOtp}>Cấp Link OTP Portal</button>
          </div>
          <div className="row">
            {s.status === 0 && <button type="button" className="btn sm" onClick={() => act(1)}>Gửi đối tác xác nhận</button>}
            {s.status === 1 && (
              <>
                <input placeholder="Lý do nếu khiếu nại..." value={note} onChange={e => setNote(e.target.value)} style={{ width: 170 }} />
                <button type="button" className="btn danger sm" onClick={() => act(3, note || 'Cần rà soát lại chứng từ')}>Khiếu nại</button>
                <button type="button" className="btn success sm" onClick={() => act(2)}>Xác nhận khớp</button>
              </>
            )}
            {s.status === 3 && (
              <>
                <button type="button" className="btn ghost sm" onClick={() => act(1)}>Gửi lại đối tác</button>
                <button type="button" className="btn sm" onClick={() => act(4)}>Chốt xử lý</button>
              </>
            )}
            {s.status === 2 && <button type="button" className="btn sm" onClick={() => act(4)}>Chốt bảng đối soát</button>}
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
      {portalTok && (
        <div className="flash ok" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
          <span>Link Portal: <strong className="mono">{portalTok.token}</strong> · OTP: <strong className="mono">{portalTok.otpCode}</strong></span>
          <button type="button" className="btn sm" onClick={() => { onClose(); nav(portalTok.portalPath) }}>Mở Portal xác nhận</button>
        </div>
      )}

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

export function StatementForm({ initialPartnerId, onClose, onSaved }) {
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
      const payload = { partnerId: Number(f.partnerId) }
      if (f.from) payload.from = f.from
      if (f.to) payload.to = f.to
      await api.createStatement(payload)
      onSaved('Đã lập bảng đối soát và đóng băng các bút toán trong kỳ.')
    } catch (e) { setErr(e.message) }
  }
  return (
    <Modal title="Lập bảng đối soát công nợ" onClose={onClose} footer={
      <><button type="button" className="btn gray sm" onClick={onClose}>Hủy</button><button type="button" className="btn sm" onClick={save}>Lập bảng &amp; Đóng băng bút toán</button></>
    }>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <div style={{ marginBottom: 10 }}>
        <label>Đối tác đối soát *</label>
        <select value={f.partnerId} onChange={e => setF({ ...f, partnerId: e.target.value })}>
          <option value="">— Chọn đối tác —</option>
          {partners.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name} (Nợ: {fmtMoney(p.balance)})</option>)}
        </select>
      </div>
      <div className="row" style={{ marginBottom: 4 }}>
        <Field label="Từ ngày"><input type="date" value={f.from} onChange={e => setF({ ...f, from: e.target.value })} /></Field>
        <Field label="Đến ngày"><input type="date" value={f.to} onChange={e => setF({ ...f, to: e.target.value })} /></Field>
      </div>
    </Modal>
  )
}
