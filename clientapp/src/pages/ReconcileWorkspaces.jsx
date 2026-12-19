import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { api, DISPUTE_STATUSES, fmtDate, fmtDateTime, fmtMoney } from '../api'
import { AgingBars, Badge, Field, Flash, Icon, Pager } from '../components/Ui'
import { PartnerFormModal } from './PartnersStatements'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'

function paginateSlice(arr, page, pageSize) {
  const totalCount = arr.length
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))
  const safePage = Math.min(Math.max(1, page), totalPages)
  const items = arr.slice((safePage - 1) * pageSize, safePage * pageSize)
  return { items, page: safePage, pageSize, totalCount, totalPages }
}

// ============================================================================
// 1. STATEMENT FULL-PAGE WORKSPACE (/statements/:id) — 4 TABS
// ============================================================================
export function StatementDetailPage({ onChanged }) {
  const { id } = useParams()
  const nav = useNavigate()
  const [s, setS] = useState(null)
  const [partner, setPartner] = useState(null)
  const [aging, setAging] = useState(null)
  const [audits, setAudits] = useState([])
  const [tab, setTab] = useState('lines')
  const [q, setQ] = useState('')
  const [typeFilter, setTypeFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [note, setNote] = useState('')
  const [portalTok, setPortalTok] = useState(null)
  const [msg, setMsg] = useState(null)
  const [err, setErr] = useState(null)

  const flash = (ok, text) => {
    setMsg({ ok, text })
    setTimeout(() => setMsg(cur => (cur?.text === text ? null : cur)), 4500)
  }

  const load = async () => {
    try {
      setErr(null)
      const r = await api.statement(id)
      const st = r.data
      setS(st)
      const [pRes, agRes, auRes] = await Promise.all([
        st.partnerId ? api.partner(st.partnerId).catch(() => null) : Promise.resolve(null),
        st.partnerId ? api.partnerAging(st.partnerId).catch(() => null) : Promise.resolve(null),
        api.auditLogs({ page: 1, pageSize: 50 }).catch(() => null)
      ])
      setPartner(pRes?.data || null)
      setAging(agRes?.data || null)
      const rawLogs = auRes?.data?.items || auRes?.data || []
      setAudits(rawLogs.filter(a =>
        String(a.recordId || '') === String(st.id) ||
        String(a.recordId || '') === String(st.no) ||
        String(a.entityName || '').toLowerCase().includes('statement') ||
        String(a.details || '').includes(st.no)
      ))
    } catch (e) {
      setErr(e.message)
    }
  }

  useEffect(() => { load() }, [id])

  const act = async (status, n) => {
    try {
      const r = await api.setStatus(id, status, n)
      flash(true, r.data.msg)
      await load()
      onChanged?.()
    } catch (e) { flash(false, e.message) }
  }

  const issueOtp = async () => {
    try {
      const r = await api.issuePortalToken(id, 'recon_ops')
      setPortalTok(r.data.data)
      flash(true, r.data.msg)
      await load()
      onChanged?.()
    } catch (e) { flash(false, e.message) }
  }

  const filteredLines = useMemo(() => {
    const lines = s?.lines || []
    const k = q.trim().toLowerCase()
    return lines.filter(l => {
      if (typeFilter !== '' && String(l.type) !== typeFilter) return false
      if (!k) return true
      return [l.docNo, l.typeText, l.note].some(x => String(x || '').toLowerCase().includes(k))
    })
  }, [s, q, typeFilter])

  const pagedLines = paginateSlice(filteredLines, page, pageSize)

  const exportCfg = useMemo(() => ({
    title: s ? `Bảng đối soát ${s.no}` : 'Chi tiết Bảng đối soát',
    fileNameBase: s ? `MiniReconcile-BangDoiSoat-${s.no}` : 'MiniReconcile-BangDoiSoat',
    onExportExcel: () => api.exportTableExcel({
      title: `Chi tiết Bảng đối soát ${s?.no || id}`,
      fileName: `MiniReconcile-BangDoiSoat-${s?.no || id}.xlsx`,
      headers: ['Ngày CT', 'Số chứng từ', 'Loại', 'Số tiền (VND)', 'Diễn giải'],
      rows: filteredLines.map(l => [fmtDate(l.entryDate), l.docNo || '—', l.typeText, l.amount || 0, l.note || ''])
    }),
    onExportPdf: () => api.exportPdf({ statementId: Number(id) })
  }), [s, id, filteredLines])
  useVinaPageExport(exportCfg, [exportCfg])

  if (err) {
    return (
      <div className="card">
        <Flash msg={{ ok: false, text: err }} />
        <button type="button" className="btn ghost sm" onClick={() => nav('/statements')}>← Quay lại Danh sách Bảng đối soát</button>
      </div>
    )
  }
  if (!s) return <div className="card"><p className="muted">Đang tải không gian làm việc Bảng đối soát...</p></div>

  const steps = ['Nháp', 'Đã gửi', s.status === 3 ? 'Khiếu nại' : 'Xác nhận', 'Đã chốt']
  const curIdx = s.status === 4 ? 3 : s.status === 3 ? 2 : s.status
  const statusCss = s.status === 4 ? 'dark' : s.status === 3 ? 'danger' : s.status === 2 ? 'success' : s.status === 1 ? 'info' : 'secondary'

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header" style={{ alignItems: 'flex-start' }}>
          <div>
            <div className="row" style={{ gap: 8, marginBottom: 6 }}>
              <button type="button" className="btn ghost xs" onClick={() => nav('/statements')}>← Danh sách Bảng đối soát</button>
              <Badge text={s.statusText} css={statusCss} />
              {s.confirmedAt && <span className="pill">Xác nhận lúc {fmtDateTime(s.confirmedAt)}</span>}
            </div>
            <h1 className="card-title" style={{ fontSize: 19 }}>Bảng đối soát công nợ {s.no}</h1>
            <div className="muted" style={{ marginTop: 2 }}>
              Đối tác: <strong>{s.partner || '—'}</strong> · Kỳ đối soát: <strong>{fmtDate(s.fromDate)} – {fmtDate(s.toDate)}</strong> · {(s.lines || []).length} chứng từ đóng băng
            </div>
          </div>
          <div className="row" style={{ gap: 6 }}>
            {s.partnerId && (
              <button type="button" className="btn ghost sm" onClick={() => nav(`/partners/${s.partnerId}`)}>
                <Icon name="users" size={14} /> Mở Sổ cái Đối tác
              </button>
            )}
            <button type="button" className="btn ghost sm" onClick={() => api.exportConfirmationLetterPdf({ statementId: s.id })}>
              <Icon name="printer" size={14} /> Thư Xác Nhận PDF
            </button>
            <button type="button" className="btn ghost sm" onClick={issueOtp}>
              <Icon name="doc" size={14} /> Cấp Link OTP Portal
            </button>
            {s.status === 0 && <button type="button" className="btn sm" onClick={() => act(1)}>Gửi đối tác xác nhận</button>}
            {s.status === 1 && <button type="button" className="btn success sm" onClick={() => act(2)}>Xác nhận khớp</button>}
            {s.status === 2 && <button type="button" className="btn sm" onClick={() => act(4)}>Chốt bảng đối soát</button>}
            {s.status === 3 && <button type="button" className="btn sm" onClick={() => act(4)}>Chốt xử lý</button>}
          </div>
        </div>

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

        {s.disputeNote && <div className="flash err" style={{ marginTop: 10 }}>Ghi chú khiếu nại từ đối tác: <strong>{s.disputeNote}</strong></div>}
        {portalTok && (
          <div className="flash ok" style={{ marginTop: 10 }}>
            <span>Link Portal OTP đã phát hành: <strong className="mono">{portalTok.token}</strong> · Mã OTP: <strong className="mono">{portalTok.otpCode}</strong></span>
            <button type="button" className="btn sm" onClick={() => nav(portalTok.portalPath)}>Mở Cổng Xác nhận Đối tác</button>
          </div>
        )}
      </div>

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Số dư đầu kỳ</span><span className="badge secondary">Opening</span></div>
          <div className="kpi-val tnum">{fmtMoney(s.openingBalance)}</div>
          <div className="kpi-sub"><span>Từ ngày {fmtDate(s.fromDate)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Phát sinh Nợ trong kỳ</span><span className="badge danger">Debit</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--err)' }}>{fmtMoney(s.totalDebit)}</div>
          <div className="kpi-sub"><span>{(s.lines || []).filter(l => l.type === 0).length} chứng từ ghi nợ</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Phát sinh Có (Thanh toán)</span><span className="badge success">Credit</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--ok)' }}>{fmtMoney(s.totalCredit)}</div>
          <div className="kpi-sub"><span>{(s.lines || []).filter(l => l.type === 1).length} phiếu thu / bù trừ</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Số dư cuối kỳ chốt</span><span className="badge primary">Closing</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(s.closingBalance)}</div>
          <div className="kpi-sub"><span>Đến ngày {fmtDate(s.toDate)}</span></div>
        </div>
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'lines' ? 'active' : ''}`} onClick={() => setTab('lines')}>
          1. Chứng từ đóng băng ({(s.lines || []).length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'workflow' ? 'active' : ''}`} onClick={() => setTab('workflow')}>
          2. Quy trình Xác nhận &amp; Portal OTP
        </button>
        <button type="button" className={`tab-btn ${tab === 'partner' ? 'active' : ''}`} onClick={() => setTab('partner')}>
          3. Hồ sơ Đối tác &amp; Tuổi nợ FIFO
        </button>
        <button type="button" className={`tab-btn ${tab === 'audit' ? 'active' : ''}`} onClick={() => setTab('audit')}>
          4. Nhật ký Kiểm toán ({audits.length})
        </button>
      </div>

      {tab === 'lines' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Chi tiết chứng từ đã đóng băng trong kỳ đối soát</h2>
              <div className="muted">Các bút toán này đã được khóa bất biến (Frozen) gắn với bảng {s.no}</div>
            </div>
          </div>
          <div className="filter-bar">
            <div className="f-item" style={{ maxWidth: 320 }}>
              <label>Tìm theo số chứng từ hoặc diễn giải</label>
              <input value={q} onChange={e => { setQ(e.target.value); setPage(1) }} placeholder="VD: HD-2026, PT-..." />
            </div>
            <div className="f-item" style={{ maxWidth: 200 }}>
              <label>Loại bút toán</label>
              <select value={typeFilter} onChange={e => { setTypeFilter(e.target.value); setPage(1) }}>
                <option value="">— Tất cả —</option>
                <option value="0">Ghi nợ (Hóa đơn)</option>
                <option value="1">Thanh toán (Phiếu thu)</option>
              </select>
            </div>
          </div>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Ngày chứng từ</th>
                  <th>Số chứng từ</th>
                  <th>Loại phát sinh</th>
                  <th className="right">Số tiền (VND)</th>
                  <th className="right">Tác động số dư</th>
                  <th>Diễn giải</th>
                </tr>
              </thead>
              <tbody>
                {pagedLines.items.map((l, i) => (
                  <tr key={l.id || i}>
                    <td className="tnum">{fmtDate(l.entryDate)}</td>
                    <td className="mono" style={{ fontWeight: 700 }}>{l.docNo || '—'}</td>
                    <td style={{ color: l.type === 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 600 }}>{l.typeText}</td>
                    <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.amount)}</td>
                    <td className="right tnum" style={{ color: (l.signed ?? 0) >= 0 ? 'var(--err)' : 'var(--ok)' }}>
                      {(l.signed ?? 0) >= 0 ? '+' : ''}{fmtMoney(l.signed ?? (l.type === 0 ? l.amount : -l.amount))}
                    </td>
                    <td className="muted">{l.note || '—'}</td>
                  </tr>
                ))}
                {pagedLines.items.length === 0 && (
                  <tr><td colSpan={6} className="muted center" style={{ padding: 20 }}>Không có chứng từ phù hợp bộ lọc.</td></tr>
                )}
              </tbody>
            </table>
          </div>
          <Pager page={pagedLines.page} pageSize={pageSize} totalCount={pagedLines.totalCount} totalPages={pagedLines.totalPages}
            onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
        </div>
      )}

      {tab === 'workflow' && (
        <div className="charts-grid">
          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Điều khiển Trạng thái Đối soát</h2>
              <Badge text={s.statusText} css={statusCss} />
            </div>
            <p className="muted" style={{ marginTop: 0 }}>
              Chu trình kiểm soát: <strong>Nháp (0) → Đã gửi (1) → Xác nhận khớp (2) / Khiếu nại (3) → Đã chốt (4)</strong>.
            </p>
            <Field label="Ghi chú xác nhận / Lý do khiếu nại">
              <textarea rows={3} value={note} onChange={e => setNote(e.target.value)} placeholder="Nhập ghi chú đối chiếu, số công văn hoặc lý do khiếu nại nếu số liệu lệch..." />
            </Field>
            <div className="row" style={{ marginTop: 12 }}>
              {s.status === 0 && <button type="button" className="btn sm" onClick={() => act(1, note)}>1. Gửi đối tác xác nhận</button>}
              {s.status === 1 && (
                <>
                  <button type="button" className="btn success sm" onClick={() => act(2, note)}>Xác nhận khớp số dư</button>
                  <button type="button" className="btn danger sm" onClick={() => act(3, note || 'Cần rà soát lại chứng từ')}>Đánh dấu Khiếu nại</button>
                </>
              )}
              {s.status === 3 && (
                <>
                  <button type="button" className="btn ghost sm" onClick={() => act(1, note)}>Gửi lại đối tác</button>
                  <button type="button" className="btn sm" onClick={() => act(4, note)}>Chốt xử lý</button>
                </>
              )}
              {s.status === 2 && <button type="button" className="btn sm" onClick={() => act(4, note)}>Chốt bảng đối soát (Closed)</button>}
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Cổng Xác nhận OTP Đối tác &amp; Chứng từ PDF</h2>
            </div>
            <p className="muted" style={{ marginTop: 0 }}>
              Phát hành mã OTP 6 chữ số bảo mật để đối tác tự đăng nhập Portal xác nhận công nợ trực tuyến hoặc tải Thư Xác Nhận Số Dư ký đóng dấu.
            </p>
            <div className="row" style={{ gap: 8 }}>
              <button type="button" className="btn sm" onClick={issueOtp}>Cấp Link &amp; Mã OTP Portal</button>
              <button type="button" className="btn ghost sm" onClick={() => api.exportConfirmationLetterPdf({ statementId: s.id })}>Tải Thư Xác Nhận PDF</button>
              <button type="button" className="btn ghost sm" onClick={() => api.exportPdf({ statementId: s.id })}>In Biên bản Đối soát</button>
            </div>
            {portalTok && (
              <div className="dl" style={{ marginTop: 14 }}>
                <div className="dl-item"><span className="k">Token Portal</span><span className="v mono">{portalTok.token}</span></div>
                <div className="dl-item"><span className="k">Mã OTP</span><span className="v mono">{portalTok.otpCode}</span></div>
              </div>
            )}
          </div>
        </div>
      )}

      {tab === 'partner' && (
        <div className="charts-grid">
          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Thông tin Đối tác &amp; Tuổi nợ FIFO</h2>
              {s.partnerId && <button type="button" className="btn ghost xs" onClick={() => nav(`/partners/${s.partnerId}`)}>Mở toàn trang Đối tác →</button>}
            </div>
            {partner ? (
              <>
                <div className="dl">
                  <div className="dl-item"><span className="k">Mã đối tác</span><span className="v mono">{partner.code}</span></div>
                  <div className="dl-item"><span className="k">MST / SĐT</span><span className="v mono">{partner.taxCode || '—'} · {partner.phone || '—'}</span></div>
                  <div className="dl-item"><span className="k">Dư AR hiện tại</span><span className="v tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(partner.balance)}</span></div>
                  <div className="dl-item"><span className="k">Hạn mức tín dụng</span><span className="v tnum">{fmtMoney(partner.creditLimit)}</span></div>
                </div>
                {partner.aging && <AgingBars a={partner.aging} />}
              </>
            ) : <p className="muted">Không có dữ liệu chi tiết đối tác.</p>}
          </div>

          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Chứng từ AR quá hạn &amp; Dự phòng TT48</h2>
              {aging && <Badge text={`TT48: ${fmtMoney(aging.tt48ProvisionTotal)}`} css={aging.tt48ProvisionTotal > 0 ? 'warning' : 'success'} />}
            </div>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Chứng từ</th><th>Hạn TT</th><th className="right">Còn lại</th><th className="right">Quá hạn</th><th className="right">TT48</th></tr></thead>
                <tbody>
                  {(aging?.arOpenItems || []).map((it, idx) => (
                    <tr key={idx}>
                      <td className="mono" style={{ fontWeight: 600 }}>{it.docNo}</td>
                      <td>{fmtDate(it.dueDate)}</td>
                      <td className="right tnum">{fmtMoney(it.remainingAmount)}</td>
                      <td className="right"><Badge text={it.daysOverdue > 0 ? `${it.daysOverdue}N` : 'Trong hạn'} css={it.daysOverdue > 90 ? 'danger' : it.daysOverdue > 0 ? 'warning' : 'success'} /></td>
                      <td className="right tnum">{it.tt48RatePct}%</td>
                    </tr>
                  ))}
                  {(aging?.arOpenItems || []).length === 0 && <tr><td colSpan={5} className="muted center" style={{ padding: 16 }}>Không có khoản AR mở.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {tab === 'audit' && (
        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Nhật ký Kiểm toán &amp; Lịch sử thao tác bảng {s.no}</h2>
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Thời gian</th><th>Hành động</th><th>Người thực hiện</th><th>Thực thể</th><th>Chi tiết</th></tr></thead>
              <tbody>
                {audits.map((a, idx) => (
                  <tr key={a.id || idx}>
                    <td className="muted tnum">{fmtDateTime(a.createdAt || a.timestamp)}</td>
                    <td><Badge text={a.action || 'AUDIT'} css="primary" /></td>
                    <td className="mono">{a.actor || a.userName || 'system'}</td>
                    <td className="mono">{a.entityName || 'Statement'} #{a.recordId || s.id}</td>
                    <td>{a.details || '—'}</td>
                  </tr>
                ))}
                {audits.length === 0 && (
                  <tr><td colSpan={5} className="muted center" style={{ padding: 20 }}>Chưa ghi nhận nhật ký kiểm toán phát sinh cho bảng này.</td></tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </>
  )
}

// ============================================================================
// 2. PARTNER FULL-PAGE WORKSPACE (/partners/:id) — ESCAPES maxHeight: 240px!
// ============================================================================
export function PartnerDetailPage({ onChanged, onOpenCreateStatement }) {
  const { id } = useParams()
  const nav = useNavigate()
  const [p, setP] = useState(null)
  const [aging, setAging] = useState(null)
  const [stmts, setStmts] = useState([])
  const [disputes, setDisputes] = useState([])
  const [audits, setAudits] = useState([])
  const [tab, setTab] = useState('ledger')
  const [q, setQ] = useState('')
  const [dirFilter, setDirFilter] = useState('')
  const [typeFilter, setTypeFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [e, setE] = useState({ entryDate: new Date().toISOString().slice(0, 10), docNo: '', type: 0, direction: 0, amount: '', dueDate: '', note: '', channelCode: 'ERP' })
  const [editEntry, setEditEntry] = useState(null)
  const [editingPartner, setEditingPartner] = useState(false)
  const [creditOrderAmt, setCreditOrderAmt] = useState('50000000')
  const [creditRes, setCreditRes] = useState(null)
  const [msg, setMsg] = useState(null)
  const [err, setErr] = useState(null)

  const flash = (ok, text) => {
    setMsg({ ok, text })
    setTimeout(() => setMsg(cur => (cur?.text === text ? null : cur)), 4500)
  }

  const load = async () => {
    try {
      setErr(null)
      const [pRes, agRes, stRes, dRes, auRes] = await Promise.all([
        api.partner(id),
        api.partnerAging(id).catch(() => null),
        api.statements({ page: 1, pageSize: 100 }).catch(() => null),
        api.disputes({}).catch(() => null),
        api.auditLogs({ page: 1, pageSize: 50 }).catch(() => null)
      ])
      const pd = pRes.data
      setP(pd)
      setAging(agRes?.data || null)
      const allSt = stRes?.data?.items || stRes?.data || []
      setStmts(allSt.filter(x => Number(x.partnerId) === Number(pd.id) || x.partner === pd.name))
      const allDisp = dRes?.data?.items || dRes?.data || []
      setDisputes(allDisp.filter(x => Number(x.partnerId) === Number(pd.id) || x.partnerName === pd.name))
      const rawLogs = auRes?.data?.items || auRes?.data || []
      setAudits(rawLogs.filter(a =>
        String(a.recordId || '') === String(pd.id) ||
        String(a.recordId || '') === String(pd.code) ||
        String(a.details || '').includes(pd.code)
      ))
    } catch (er) {
      setErr(er.message)
    }
  }

  useEffect(() => { load() }, [id])

  const saveEntry = async () => {
    try {
      const target = editEntry || e
      const payload = {
        ...target,
        type: Number(target.type),
        direction: Number(target.direction) || 0,
        amount: Number(target.amount),
        dueDate: target.dueDate || null
      }
      const r = editEntry ? await api.updateEntry(editEntry.id, payload) : await api.addEntry(id, payload)
      flash(true, r.data.msg)
      setEditEntry(null)
      setE({ entryDate: new Date().toISOString().slice(0, 10), docNo: '', type: 0, direction: 0, amount: '', dueDate: '', note: '', channelCode: 'ERP' })
      await load()
      onChanged?.()
    } catch (er) { flash(false, er.message) }
  }

  const runCreditCheck = async () => {
    if (!p) return
    try {
      const r = await api.creditCheck(p.code, Number(creditOrderAmt) || 0)
      setCreditRes(r.data)
      flash(r.data.approved, r.data.recommendation)
    } catch (er) { flash(false, er.message) }
  }

  const filteredLedger = useMemo(() => {
    const list = p?.ledger || []
    const k = q.trim().toLowerCase()
    return list.filter(l => {
      if (dirFilter !== '' && String(l.direction) !== dirFilter) return false
      if (typeFilter !== '' && String(l.type) !== typeFilter) return false
      if (!k) return true
      return [l.docNo, l.typeText, l.directionText, l.note, l.channelCode].some(x => String(x || '').toLowerCase().includes(k))
    })
  }, [p, q, dirFilter, typeFilter])

  const pagedLedger = paginateSlice(filteredLedger, page, pageSize)

  const exportCfg = useMemo(() => ({
    title: p ? `Sổ cái Đối tác ${p.code} — ${p.name}` : 'Sổ cái Đối tác',
    fileNameBase: p ? `MiniReconcile-SoCai-${p.code}` : 'MiniReconcile-SoCai',
    onExportExcel: () => api.exportTableExcel({
      title: `Sổ cái Công nợ AR/AP — ${p?.code} (${p?.name})`,
      fileName: `MiniReconcile-SoCai-${p?.code || id}.xlsx`,
      headers: ['Ngày CT', 'Số chứng từ', 'Loại', 'Hướng', 'Số tiền (VND)', 'Hạn TT', 'Trạng thái', 'Diễn giải'],
      rows: filteredLedger.map(l => [fmtDate(l.entryDate), l.docNo || '—', l.typeText, l.directionText, l.amount || 0, fmtDate(l.dueDate), l.frozen ? 'Đóng băng' : l.isReversal ? 'Đảo' : 'Mở', l.note || ''])
    }),
    onExportPdf: () => api.exportPdf({ partnerId: Number(id) })
  }), [p, id, filteredLedger])
  useVinaPageExport(exportCfg, [exportCfg])

  if (err) {
    return (
      <div className="card">
        <Flash msg={{ ok: false, text: err }} />
        <button type="button" className="btn ghost sm" onClick={() => nav('/partners')}>← Quay lại Danh bạ Đối tác</button>
      </div>
    )
  }
  if (!p) return <div className="card"><p className="muted">Đang tải hồ sơ &amp; sổ cái AR/AP đối tác...</p></div>

  const form = editEntry || e
  const setForm = editEntry ? setEditEntry : setE

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header" style={{ alignItems: 'flex-start' }}>
          <div>
            <div className="row" style={{ gap: 8, marginBottom: 6 }}>
              <button type="button" className="btn ghost xs" onClick={() => nav('/partners')}>← Danh bạ Đối tác</button>
              <span className="badge primary mono">{p.code}</span>
              <Badge text={`${p.partnerType || 'Partner'} · ${p.directionText || 'AR'}`} css="info" />
              <Badge text={p.status} css={p.status === 'CreditHold' ? 'danger' : p.status === 'Active' ? 'success' : 'secondary'} />
            </div>
            <h1 className="card-title" style={{ fontSize: 19 }}>{p.name}</h1>
            <div className="muted" style={{ marginTop: 2 }}>
              MST: <strong className="mono">{p.taxCode || '—'}</strong> · SĐT: <strong className="mono">{p.phone || '—'}</strong> · Email: {p.email || '—'} · Hạn TT: {p.paymentTermDays || 30} ngày
            </div>
          </div>
          <div className="row" style={{ gap: 6 }}>
            <button type="button" className="btn ghost sm" onClick={() => setEditingPartner(true)}>
              <Icon name="edit" size={14} /> Sửa hồ sơ
            </button>
            <button type="button" className="btn ghost sm" onClick={() => api.exportConfirmationLetterPdf({ partnerId: p.id })}>
              <Icon name="printer" size={14} /> Thư Xác Nhận PDF
            </button>
            <button type="button" className="btn ghost sm" onClick={() => { setTab('profile'); runCreditCheck() }}>
              Check Hạn mức
            </button>
            <button type="button" className="btn sm" onClick={() => onOpenCreateStatement?.(p.id)}>
              <Icon name="plus" size={14} /> Lập bảng đối soát
            </button>
          </div>
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Dư AR hiện tại (TK 131)</span><span className="badge primary">AR</span></div>
          <div className="kpi-val tnum" style={{ color: p.balance > 0 ? 'var(--err)' : 'var(--ok)' }}>{fmtMoney(p.balance)}</div>
          <div className="kpi-sub"><span>Đầu kỳ AR: {fmtMoney(p.openingBalance)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Phải trả AP (TK 331)</span><span className="badge info">AP</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--info)' }}>{fmtMoney(aging?.apBalance ?? p.openingApBalance)}</div>
          <div className="kpi-sub"><span>Đầu kỳ AP: {fmtMoney(p.openingApBalance)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Dự phòng TT48 (TK 2293)</span><span className="badge warning">TT48</span></div>
          <div className="kpi-val tnum" style={{ color: (aging?.tt48ProvisionTotal || 0) > 0 ? 'var(--warn)' : 'var(--ok)' }}>{fmtMoney(aging?.tt48ProvisionTotal || 0)}</div>
          <div className="kpi-sub"><span>{(aging?.arOpenItems || []).length} hóa đơn AR mở</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Hạn mức tín dụng</span><span className="badge secondary">Credit</span></div>
          <div className="kpi-val tnum">{fmtMoney(p.creditLimit || 0)}</div>
          <div className="kpi-sub"><span>{(p.ledger || []).length} bút toán sổ cái</span></div>
        </div>
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'ledger' ? 'active' : ''}`} onClick={() => setTab('ledger')}>
          1. Sổ cái AR/AP Toàn trang ({(p.ledger || []).length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'aging' ? 'active' : ''}`} onClick={() => setTab('aging')}>
          2. Tuổi nợ FIFO &amp; Dự phòng TT48
        </button>
        <button type="button" className={`tab-btn ${tab === 'related' ? 'active' : ''}`} onClick={() => setTab('related')}>
          3. Bảng đối soát ({stmts.length}) &amp; Tranh chấp ({disputes.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'profile' ? 'active' : ''}`} onClick={() => setTab('profile')}>
          4. Hồ sơ, Hạn mức &amp; Kiểm toán
        </button>
      </div>

      {tab === 'ledger' && (
        <>
          <div className="card">
            <div className="card-header">
              <div>
                <h2 className="card-title">Sổ cái Công nợ AR/AP Chi tiết (Toàn trang — Không giới hạn chiều cao)</h2>
                <div className="muted">Hỗ trợ lọc đa chiều, đảo bút toán bất biến (Reversal), chỉnh sửa &amp; xóa bút toán chưa đóng băng</div>
              </div>
            </div>

            <div className="filter-bar">
              <div className="f-item" style={{ maxWidth: 300 }}>
                <label>Tìm chứng từ, kênh hoặc diễn giải</label>
                <input value={q} onChange={ev => { setQ(ev.target.value); setPage(1) }} placeholder="VD: HD-2026, PT-, ERP..." />
              </div>
              <div className="f-item" style={{ maxWidth: 180 }}>
                <label>Loại bút toán</label>
                <select value={typeFilter} onChange={ev => { setTypeFilter(ev.target.value); setPage(1) }}>
                  <option value="">— Tất cả —</option>
                  <option value="0">Ghi nợ (Hóa đơn)</option>
                  <option value="1">Thanh toán (Phiếu thu)</option>
                </select>
              </div>
              <div className="f-item" style={{ maxWidth: 180 }}>
                <label>Hướng công nợ</label>
                <select value={dirFilter} onChange={ev => { setDirFilter(ev.target.value); setPage(1) }}>
                  <option value="">— AR &amp; AP —</option>
                  <option value="0">AR — Phải thu (131)</option>
                  <option value="1">AP — Phải trả (331)</option>
                </select>
              </div>
            </div>

            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Ngày CT</th>
                    <th>Số chứng từ</th>
                    <th>Loại &amp; Hướng</th>
                    <th>Kênh</th>
                    <th className="right">Số tiền (VND)</th>
                    <th>Hạn thanh toán</th>
                    <th>Diễn giải</th>
                    <th className="right">Thao tác</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedLedger.items.map(l => (
                    <tr key={l.id}>
                      <td className="tnum">{fmtDate(l.entryDate)}</td>
                      <td>
                        <span className="mono" style={{ fontWeight: 700 }}>{l.docNo || '—'}</span>{' '}
                        {l.frozen && <Badge text="Đóng băng" css="primary" />}
                        {l.isReversal && <Badge text="Bút toán đảo" css="warning" />}
                      </td>
                      <td style={{ color: l.type === 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 600 }}>
                        {l.typeText} ({l.directionText})
                      </td>
                      <td><span className="pill">{l.channelCode || 'ERP'}</span></td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.amount)}</td>
                      <td className="tnum">{fmtDate(l.dueDate)}</td>
                      <td className="muted">{l.note || '—'}</td>
                      <td className="right">
                        <div className="row" style={{ justifyContent: 'flex-end', gap: 4 }}>
                          {!l.isReversal && (
                            <button type="button" className="btn ghost xs" title="Đảo bút toán bất biến" onClick={async () => {
                              const rsn = prompt(`Lý do đảo chứng từ ${l.docNo}:`, 'Điều chỉnh sai sót số liệu')
                              if (rsn === null) return
                              try { const r = await api.reverseLedger(l.id, { actor: 'chief_acc', reason: rsn }); flash(true, r.data.msg); load(); onChanged?.() }
                              catch (er) { flash(false, er.message) }
                            }}>Đảo</button>
                          )}
                          {!l.frozen && (
                            <>
                              <button type="button" className="btn gray xs" title="Sửa" onClick={() => setEditEntry({ ...l, entryDate: String(l.entryDate).slice(0, 10), dueDate: l.dueDate ? String(l.dueDate).slice(0, 10) : '' })}><Icon name="edit" size={11} /></button>
                              <button type="button" className="btn gray xs" title="Xóa" onClick={async () => {
                                if (!confirm(`Xóa bút toán ${l.docNo}?`)) return
                                try { const r = await api.deleteEntry(l.id); flash(true, r.data.msg); load(); onChanged?.() }
                                catch (er) { flash(false, er.message) }
                              }}><Icon name="trash" size={11} /></button>
                            </>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                  {pagedLedger.items.length === 0 && (
                    <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Chưa có phát sinh sổ cái khớp bộ lọc.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
            <Pager page={pagedLedger.page} pageSize={pageSize} totalCount={pagedLedger.totalCount} totalPages={pagedLedger.totalPages}
              onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
          </div>

          <div className="card" style={{ background: 'var(--surface-subtle)' }}>
            <div className="card-header">
              <div>
                <h2 className="card-title">{editEntry ? `Chỉnh sửa bút toán ${editEntry.docNo}` : 'Ghi phát sinh công nợ / thanh toán mới vào Sổ cái'}</h2>
                <div className="muted">Cập nhật trực tiếp vào sổ cái công nợ 131/331 và tự động tính lại tuổi nợ FIFO</div>
              </div>
              {editEntry && <button type="button" className="btn gray sm" onClick={() => setEditEntry(null)}>Hủy sửa</button>}
            </div>
            <div className="form-grid">
              <Field label="Ngày chứng từ"><input type="date" value={form.entryDate} onChange={ev => setForm({ ...form, entryDate: ev.target.value })} /></Field>
              <Field label="Số chứng từ"><input placeholder="HD-2026 / PT-01" value={form.docNo} onChange={ev => setForm({ ...form, docNo: ev.target.value })} /></Field>
              <Field label="Loại"><select value={form.type} onChange={ev => setForm({ ...form, type: ev.target.value })}><option value={0}>Ghi nợ (Hóa đơn)</option><option value={1}>Thanh toán (Phiếu thu)</option></select></Field>
              <Field label="Hướng"><select value={form.direction} onChange={ev => setForm({ ...form, direction: ev.target.value })}><option value={0}>AR (Phải thu)</option><option value={1}>AP (Phải trả)</option></select></Field>
              <Field label="Số tiền (VND) *"><input type="number" placeholder="0" value={form.amount} onChange={ev => setForm({ ...form, amount: ev.target.value })} /></Field>
              <Field label="Hạn thanh toán"><input type="date" value={form.dueDate || ''} onChange={ev => setForm({ ...form, dueDate: ev.target.value })} /></Field>
              <div style={{ gridColumn: '1 / -1' }}><Field label="Diễn giải / Ghi chú"><input placeholder="Nội dung hóa đơn / phiếu thu..." value={form.note || ''} onChange={ev => setForm({ ...form, note: ev.target.value })} /></Field></div>
            </div>
            <div style={{ marginTop: 12, display: 'flex', justifyContent: 'flex-end' }}>
              <button type="button" className="btn sm" onClick={saveEntry} disabled={!Number(form.amount)}>
                {editEntry ? 'Cập nhật bút toán' : '+ Ghi bút toán vào Sổ cái'}
              </button>
            </div>
          </div>
        </>
      )}

      {tab === 'aging' && (
        <div className="charts-grid">
          <div className="card">
            <div className="card-header"><h2 className="card-title">Phân bổ Tuổi nợ FIFO (5 bậc quá hạn)</h2></div>
            {p.aging ? <AgingBars a={p.aging} /> : <p className="muted">Chưa có dữ liệu tuổi nợ.</p>}
          </div>
          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Chứng từ AR mở &amp; Trích lập TT48/2019</h2>
              <Badge text={`Tổng dự phòng: ${fmtMoney(aging?.tt48ProvisionTotal || 0)}`} css={(aging?.tt48ProvisionTotal || 0) > 0 ? 'warning' : 'success'} />
            </div>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Chứng từ</th><th>Ngày CT</th><th>Hạn TT</th><th className="right">Còn lại</th><th className="right">Quá hạn</th><th className="right">TT48</th></tr></thead>
                <tbody>
                  {(aging?.arOpenItems || []).map((it, idx) => (
                    <tr key={idx}>
                      <td className="mono" style={{ fontWeight: 600 }}>{it.docNo}</td>
                      <td>{fmtDate(it.entryDate)}</td>
                      <td>{fmtDate(it.dueDate)}</td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(it.remainingAmount)}</td>
                      <td className="right"><Badge text={it.daysOverdue > 0 ? `${it.daysOverdue}N` : 'Trong hạn'} css={it.daysOverdue > 90 ? 'danger' : it.daysOverdue > 0 ? 'warning' : 'success'} /></td>
                      <td className="right tnum">{it.tt48RatePct}% ({fmtMoney(it.tt48Provision)})</td>
                    </tr>
                  ))}
                  {(aging?.arOpenItems || []).length === 0 && <tr><td colSpan={6} className="muted center" style={{ padding: 18 }}>Không còn khoản AR chưa tất toán.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {tab === 'related' && (
        <div className="charts-grid">
          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Bảng Đối soát Định kỳ ({stmts.length})</h2>
              <button type="button" className="btn sm" onClick={() => onOpenCreateStatement?.(p.id)}>+ Lập bảng mới</button>
            </div>
            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead><tr><th>Số bảng</th><th>Kỳ đối soát</th><th className="right">Cuối kỳ</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {stmts.map(st => (
                    <tr key={st.id} className="clickable" data-no-row-detail="true" onClick={() => nav(`/statements/${st.id}`)}>
                      <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{st.no}</td>
                      <td className="muted">{fmtDate(st.fromDate)} – {fmtDate(st.toDate)}</td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(st.closingBalance)}</td>
                      <td><Badge text={st.statusText} css={st.statusCss} /></td>
                    </tr>
                  ))}
                  {stmts.length === 0 && <tr><td colSpan={4} className="muted center" style={{ padding: 18 }}>Chưa có bảng đối soát nào.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Phiếu Tranh chấp &amp; Chênh lệch ({disputes.length})</h2>
            </div>
            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead><tr><th>Mã Ticket</th><th>Tiêu đề</th><th className="right">Chênh lệch</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {disputes.map(d => (
                    <tr key={d.id} className="clickable" data-no-row-detail="true" onClick={() => nav(`/disputes/${d.id}`)}>
                      <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{d.ticketNo}</td>
                      <td className="cell-ellipsis">{d.title}</td>
                      <td className="right tnum" style={{ color: 'var(--err)', fontWeight: 700 }}>{fmtMoney(d.discrepancyAmount)}</td>
                      <td><Badge text={d.statusText} css={d.statusCss} /></td>
                    </tr>
                  ))}
                  {disputes.length === 0 && <tr><td colSpan={4} className="muted center" style={{ padding: 18 }}>Không có phiếu tranh chấp liên quan.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {tab === 'profile' && (
        <div className="charts-grid">
          <div className="card">
            <div className="card-header">
              <h2 className="card-title">Thông tin Pháp lý &amp; Ngân hàng Đối tác</h2>
              <button type="button" className="btn ghost xs" onClick={() => setEditingPartner(true)}>Chỉnh sửa</button>
            </div>
            <div className="dl">
              <div className="dl-item"><span className="k">Mã số thuế</span><span className="v mono">{p.taxCode || '—'}</span></div>
              <div className="dl-item"><span className="k">Số TK Ngân hàng</span><span className="v mono">{p.bankAccountNo || '—'}</span></div>
              <div className="dl-item"><span className="k">Ngân hàng</span><span className="v">{p.bankName || '—'}</span></div>
              <div className="dl-item"><span className="k">Địa chỉ</span><span className="v">{p.address || '—'}</span></div>
            </div>
            <div className="section-h"><span>Kiểm tra Hạn mức Tín dụng Đơn hàng mới (Credit Check)</span></div>
            <div className="row" style={{ alignItems: 'flex-end' }}>
              <Field label="Giá trị đơn hàng dự kiến (VND)">
                <input type="number" value={creditOrderAmt} onChange={ev => setCreditOrderAmt(ev.target.value)} />
              </Field>
              <button type="button" className="btn sm" onClick={runCreditCheck}>Kiểm tra ngay</button>
            </div>
            {creditRes && (
              <div className={`flash ${creditRes.approved ? 'ok' : 'err'}`} style={{ marginTop: 10 }}>
                <span><strong>{creditRes.approved ? 'DUYỆT HẠN MỨC' : 'VƯỢT HẠN MỨC / CREDIT HOLD'}:</strong> {creditRes.recommendation}</span>
              </div>
            )}
          </div>

          <div className="card">
            <div className="card-header"><h2 className="card-title">Nhật ký Kiểm toán Đối tác ({audits.length})</h2></div>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Thời gian</th><th>Hành động</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
                <tbody>
                  {audits.map((a, i) => (
                    <tr key={a.id || i}>
                      <td className="muted tnum">{fmtDateTime(a.createdAt || a.timestamp)}</td>
                      <td><Badge text={a.action || 'AUDIT'} css="primary" /></td>
                      <td className="mono">{a.actor || 'system'}</td>
                      <td>{a.details || '—'}</td>
                    </tr>
                  ))}
                  {audits.length === 0 && <tr><td colSpan={4} className="muted center" style={{ padding: 18 }}>Chưa có nhật ký kiểm toán.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {editingPartner && (
        <PartnerFormModal
          initial={{ ...p, direction: typeof p.direction === 'number' ? p.direction : (p.direction === 'AP' ? 1 : p.direction === 'Both' ? 2 : 0) }}
          onClose={() => setEditingPartner(false)}
          onSaved={m => { setEditingPartner(false); flash(true, m); load(); onChanged?.() }}
        />
      )}
    </>
  )
}

// ============================================================================
// 3. DISPUTE FULL-PAGE WORKSPACE (/disputes/:id) — 3-WAY COMPARE + WRITE-OFF
// ============================================================================
export function DisputeDetailPage({ onChanged }) {
  const { id } = useParams()
  const nav = useNavigate()
  const [d, setD] = useState(null)
  const [wb, setWb] = useState(null)
  const [partner, setPartner] = useState(null)
  const [tab, setTab] = useState('threeway')
  const [note, setNote] = useState('')
  const [glCode, setGlCode] = useState('6425')
  const [woAmount, setWoAmount] = useState('')
  const [makerId, setMakerId] = useState('recon_maker')
  const [checkerId, setCheckerId] = useState('chief_acc')
  const [comment, setComment] = useState('')
  const [msg, setMsg] = useState(null)
  const [err, setErr] = useState(null)

  const flash = (ok, text) => {
    setMsg({ ok, text })
    setTimeout(() => setMsg(cur => (cur?.text === text ? null : cur)), 4500)
  }

  const load = async () => {
    try {
      setErr(null)
      const [dRes, wbRes] = await Promise.all([
        api.dispute(id),
        api.threeWay().catch(() => null)
      ])
      const t = dRes.data
      setD(t)
      setWb(wbRes?.data || null)
      setNote(t.resolutionNote || '')
      setGlCode(t.proposedWriteOffGl || t.writeOffGlCode || '6425')
      setWoAmount(String(t.proposedAmount || t.discrepancyAmount || ''))
      if (t.partnerId) {
        api.partner(t.partnerId).then(r => setPartner(r.data)).catch(() => setPartner(null))
      } else {
        setPartner(null)
      }
    } catch (er) {
      setErr(er.message)
    }
  }

  useEffect(() => { load() }, [id])

  const proposeWo = async () => {
    try {
      const r = await api.proposeWriteOff(d.id, { glCode, amount: Number(woAmount) || d.discrepancyAmount, note, makerId })
      flash(true, r.data.msg)
      setD(r.data.ticket)
      onChanged?.()
    } catch (e) { flash(false, e.message) }
  }

  const approveWo = async () => {
    try {
      const r = await api.approveWriteOff(d.id, { checkerId, note })
      flash(true, r.data.msg)
      setD(r.data.ticket)
      onChanged?.()
    } catch (e) { flash(false, e.message) }
  }

  const rejectWo = async () => {
    try {
      const r = await api.rejectWriteOff(d.id, { checkerId, note: note || 'Yêu cầu bổ sung chứng từ' })
      flash(true, r.data.msg)
      setD(r.data.ticket)
      onChanged?.()
    } catch (e) { flash(false, e.message) }
  }

  const transition = async (toStatus) => {
    try {
      const r = await api.transitionDispute(d.id, { status: toStatus, note, writeOffGlCode: toStatus === 4 ? glCode : null, actor: 'Kế toán Đối soát' })
      flash(true, r.data.msg)
      setD(r.data.ticket)
      onChanged?.()
    } catch (e) { flash(false, e.message) }
  }

  const sendComment = async () => {
    if (!comment.trim()) return
    try {
      const r = await api.addDisputeComment(d.id, { note: comment, actor: 'Kế toán Đối soát' })
      setD(r.data.ticket)
      setComment('')
      flash(true, r.data.msg)
    } catch (e) { flash(false, e.message) }
  }

  const parsedLogs = useMemo(() => {
    try { return JSON.parse(d?.activityLogJson || '[]') } catch { return [] }
  }, [d])

  // Match related 3-way lines (Bank 112 <-> Sàn/COD <-> Sổ cái ERP) by refDocNo / partner / channel
  const compare = useMemo(() => {
    if (!d || !wb) return { banks: [], plats: [], ledgers: [] }
    const ref = String(d.refDocNo || '').trim().toLowerCase()
    const ch = String(d.sourceChannel || '').trim().toLowerCase()
    const matchText = (fields) => ref && fields.some(f => String(f || '').toLowerCase().includes(ref))
    let banks = (wb.bankLines || []).filter(b => matchText([b.bankRefNo, b.parsedDocNo, b.description, b.matchedGroupCode]))
    let plats = (wb.platformLines || []).filter(p => matchText([p.orderCode, p.bankRefNo, p.trackingNo, p.matchedGroupCode]))
    let ledgers = (wb.ledgerLines || []).filter(l => matchText([l.docNo, l.note, l.matchGroupCode]))

    if (banks.length === 0 && d.partnerId) banks = (wb.bankLines || []).filter(b => Number(b.partnerId) === Number(d.partnerId)).slice(0, 5)
    if (plats.length === 0) plats = (wb.platformLines || []).filter(p => (d.partnerId && Number(p.partnerId) === Number(d.partnerId)) || String(p.platformCode || '').toLowerCase().includes(ch)).slice(0, 5)
    if (ledgers.length === 0 && d.partnerId) ledgers = (wb.ledgerLines || []).filter(l => Number(l.partnerId) === Number(d.partnerId)).slice(0, 5)
    return { banks, plats, ledgers }
  }, [d, wb])

  const exportCfg = useMemo(() => ({
    title: d ? `Phiếu Tranh chấp ${d.ticketNo}` : 'Chi tiết Phiếu Tranh chấp',
    fileNameBase: d ? `MiniReconcile-Dispute-${d.ticketNo}` : 'MiniReconcile-Dispute',
    onExportExcel: () => api.exportTableExcel({
      title: `Phiếu Tranh chấp ${d?.ticketNo || id}`,
      fileName: `MiniReconcile-Dispute-${d?.ticketNo || id}.xlsx`,
      headers: ['Thời gian', 'Hành động', 'Người thực hiện', 'Ghi chú'],
      rows: parsedLogs.map(lg => [fmtDateTime(lg.at), lg.action, lg.actor, lg.note || ''])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: `HỒ SƠ TRANH CHẤP ${d?.ticketNo || id} — ${d?.title || ''}`,
      fileName: `MiniReconcile-Dispute-${d?.ticketNo || id}.pdf`,
      headers: ['Thời gian', 'Hành động', 'Người thực hiện', 'Ghi chú'],
      rows: parsedLogs.map(lg => [fmtDateTime(lg.at), lg.action, lg.actor, lg.note || ''])
    })
  }), [d, id, parsedLogs])
  useVinaPageExport(exportCfg, [exportCfg])

  if (err) {
    return (
      <div className="card">
        <Flash msg={{ ok: false, text: err }} />
        <button type="button" className="btn ghost sm" onClick={() => nav('/disputes')}>← Quay lại Danh sách Tranh chấp</button>
      </div>
    )
  }
  if (!d) return <div className="card"><p className="muted">Đang tải hồ sơ tranh chấp &amp; đối chiếu 3 chiều...</p></div>

  const steps = ['Unmatched', 'Investigating', 'Disputed', d.status === 4 ? 'WriteOff' : 'Resolved']
  const stepIdx = d.status === 4 ? 3 : d.status
  const bankTotal = compare.banks.reduce((s, x) => s + Number(x.amount || 0), 0)
  const platTotal = compare.plats.reduce((s, x) => s + Number(x.netPayoutAmount || 0), 0)
  const ledgerTotal = compare.ledgers.reduce((s, x) => s + Number(x.amount || 0), 0)

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header" style={{ alignItems: 'flex-start' }}>
          <div>
            <div className="row" style={{ gap: 8, marginBottom: 6 }}>
              <button type="button" className="btn ghost xs" onClick={() => nav('/disputes')}>← Danh sách Tranh chấp</button>
              <span className="badge primary mono">{d.ticketNo}</span>
              <Badge text={d.statusText} css={d.statusCss} />
              <Badge text={d.isSlaBreached ? 'Quá SLA 48h' : `SLA: ${fmtDateTime(d.slaDueAt)}`} css={d.isSlaBreached ? 'danger' : 'secondary'} />
              {d.writeOffGlCode && <span className="pill mono">TK {d.writeOffGlCode}</span>}
            </div>
            <h1 className="card-title" style={{ fontSize: 19 }}>{d.title}</h1>
            <div className="muted" style={{ marginTop: 2 }}>
              Kênh nguồn: <strong>{d.sourceChannel}</strong> · Chứng từ tham chiếu: <strong className="mono">{d.refDocNo || '—'}</strong> · Đối tác: <strong>{d.partnerName || 'Chưa định danh'}</strong>
            </div>
          </div>
          <div className="row" style={{ gap: 6 }}>
            {d.partnerId && (
              <button type="button" className="btn ghost sm" onClick={() => nav(`/partners/${d.partnerId}`)}>
                <Icon name="users" size={14} /> Mở Đối tác
              </button>
            )}
            <button type="button" className="btn ghost sm" onClick={() => nav('/three-way')}>
              <Icon name="threeway" size={14} /> Bàn 3 Chiều
            </button>
            {d.status === 0 && <button type="button" className="btn sm" onClick={() => transition(1)}>Tiếp nhận Điều tra</button>}
            {(d.status === 0 || d.status === 1) && <button type="button" className="btn warning sm" onClick={() => transition(2)}>Chuyển Khiếu nại</button>}
            {(d.status === 1 || d.status === 2) && <button type="button" className="btn success sm" onClick={() => transition(3)}>Đóng Giải quyết (Resolved)</button>}
            {d.status === 3 && <button type="button" className="btn ghost sm" onClick={() => transition(1)}>Mở lại điều tra</button>}
          </div>
        </div>

        <div className="stepper">
          {steps.map((lbl, idx) => (
            <div key={lbl} className={`step-node ${idx < stepIdx ? 'done' : ''} ${idx === stepIdx ? 'active' : ''}`}>
              <div className="step-dot">{idx < stepIdx ? '✓' : idx + 1}</div>
              <div className="step-label">{lbl}</div>
              {idx < steps.length - 1 && <div className="step-line" />}
            </div>
          ))}
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Giá trị Chênh lệch</span><span className="badge danger">Variance</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--err)' }}>{fmtMoney(d.discrepancyAmount)}</div>
          <div className="kpi-sub"><span>Mã lý do: {d.reasonCode}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Sao kê NH 112 đối ứng</span><span className="badge primary">Bank 112</span></div>
          <div className="kpi-val tnum">{fmtMoney(bankTotal)}</div>
          <div className="kpi-sub"><span>{compare.banks.length} dòng sao kê liên quan</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Sàn TMĐT / NVC COD</span><span className="badge info">COD / Net</span></div>
          <div className="kpi-val tnum">{fmtMoney(platTotal)}</div>
          <div className="kpi-sub"><span>{compare.plats.length} phiên quyết toán</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Maker-Checker Write-Off</span><span className="badge warning">GL {d.writeOffGlCode || d.proposedWriteOffGl || glCode}</span></div>
          <div className="kpi-val" style={{ fontSize: 17 }}>{d.approvalStatus || 'None'}</div>
          <div className="kpi-sub"><span>Phụ trách: {d.assignedTo || 'Chưa phân công'}</span></div>
        </div>
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'threeway' ? 'active' : ''}`} onClick={() => setTab('threeway')}>
          1. Đối chiếu 3 Chiều (Bank ↔ COD ↔ Sổ cái)
        </button>
        <button type="button" className={`tab-btn ${tab === 'writeoff' ? 'active' : ''}`} onClick={() => setTab('writeoff')}>
          2. Maker-Checker Write-Off &amp; Xử lý
        </button>
        <button type="button" className={`tab-btn ${tab === 'timeline' ? 'active' : ''}`} onClick={() => setTab('timeline')}>
          3. Trao đổi &amp; Nhật ký ({parsedLogs.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'partner' ? 'active' : ''}`} onClick={() => setTab('partner')}>
          4. Hồ sơ Đối tác liên quan
        </button>
      </div>

      {tab === 'threeway' && (
        <>
          <div className="card">
            <div className="card-header">
              <div>
                <h2 className="card-title">So sánh Trực tiếp 3 Nguồn: Bank 112 ↔ Sàn/COD ↔ Sổ cái 131/331</h2>
                <div className="muted">Đối chiếu song song theo chứng từ tham chiếu <span className="mono">{d.refDocNo || '—'}</span> và đối tác để định vị nguyên nhân lệch {fmtMoney(d.discrepancyAmount)}</div>
              </div>
              <div className="row">
                <span className="pill tnum">Δ Bank − COD: <strong>{fmtMoney(bankTotal - platTotal)}</strong></span>
                <span className="pill tnum">Δ COD − Sổ cái: <strong>{fmtMoney(platTotal - ledgerTotal)}</strong></span>
              </div>
            </div>

            <div className="workbench-grid" style={{ marginBottom: 0 }}>
              <div className="card" style={{ marginBottom: 0, padding: 12, borderColor: 'var(--brand-border)' }}>
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
                  <strong style={{ color: 'var(--brand)' }}>1. Sao kê Ngân hàng 112 ({compare.banks.length})</strong>
                  <span className="tnum" style={{ fontWeight: 700 }}>{fmtMoney(bankTotal)}</span>
                </div>
                <div className="table-wrap">
                  <table>
                    <thead><tr><th>NH / Mã GD</th><th className="right">Số tiền</th></tr></thead>
                    <tbody>
                      {compare.banks.map(b => (
                        <tr key={b.id}>
                          <td>
                            <div className="mono" style={{ fontWeight: 700 }}>{b.bankCode} · {b.bankRefNo}</div>
                            <div className="muted">{b.parsedDocNo || b.description}</div>
                            <div style={{ marginTop: 4 }}><Badge text={b.matchStatusText} css={b.matchStatusCss} /></div>
                          </td>
                          <td className="right tnum" style={{ fontWeight: 700, whiteSpace: 'nowrap' }}>{fmtMoney(b.amount)}</td>
                        </tr>
                      ))}
                      {compare.banks.length === 0 && <tr><td colSpan={2} className="muted center" style={{ padding: 16 }}>Chưa có dòng Bank 112 khớp mã tham chiếu.</td></tr>}
                    </tbody>
                  </table>
                </div>
              </div>

              <div className="card" style={{ marginBottom: 0, padding: 12, borderColor: 'var(--info-border)' }}>
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
                  <strong style={{ color: 'var(--info)' }}>2. Sàn TMĐT / NVC COD ({compare.plats.length})</strong>
                  <span className="tnum" style={{ fontWeight: 700 }}>{fmtMoney(platTotal)}</span>
                </div>
                <div className="table-wrap">
                  <table>
                    <thead><tr><th>Sàn / Mã đơn</th><th className="right">Net Payout</th></tr></thead>
                    <tbody>
                      {compare.plats.map(pl => (
                        <tr key={pl.id}>
                          <td>
                            <div className="mono" style={{ fontWeight: 700 }}>{pl.platformCode} · {pl.orderCode}</div>
                            <div className="muted">Phí {fmtMoney(pl.platformFee)} · Thuế {fmtMoney(pl.taxWithheld)}</div>
                            <div style={{ marginTop: 4 }}><Badge text={pl.matchStatusText} css={pl.matchStatusCss} /></div>
                          </td>
                          <td className="right tnum" style={{ fontWeight: 700, whiteSpace: 'nowrap' }}>{fmtMoney(pl.netPayoutAmount)}</td>
                        </tr>
                      ))}
                      {compare.plats.length === 0 && <tr><td colSpan={2} className="muted center" style={{ padding: 16 }}>Chưa có dòng Sàn/COD tương ứng.</td></tr>}
                    </tbody>
                  </table>
                </div>
              </div>

              <div className="card" style={{ marginBottom: 0, padding: 12, borderColor: 'var(--ok-border)' }}>
                <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
                  <strong style={{ color: 'var(--ok)' }}>3. Sổ cái Công nợ ERP ({compare.ledgers.length})</strong>
                  <span className="tnum" style={{ fontWeight: 700 }}>{fmtMoney(ledgerTotal)}</span>
                </div>
                <div className="table-wrap">
                  <table>
                    <thead><tr><th>Chứng từ / ĐT</th><th className="right">Số tiền</th></tr></thead>
                    <tbody>
                      {compare.ledgers.map(l => (
                        <tr key={l.id}>
                          <td>
                            <div className="mono" style={{ fontWeight: 700 }}>{l.docNo}</div>
                            <div className="muted">{l.partnerName || l.partnerCode}</div>
                            <div style={{ marginTop: 4 }}><Badge text={l.matchStatusText} css={l.matchStatusCss} /></div>
                          </td>
                          <td className="right tnum" style={{ fontWeight: 700, whiteSpace: 'nowrap' }}>{fmtMoney(l.amount)}</td>
                        </tr>
                      ))}
                      {compare.ledgers.length === 0 && <tr><td colSpan={2} className="muted center" style={{ padding: 16 }}>Chưa có bút toán Sổ cái đối ứng.</td></tr>}
                    </tbody>
                  </table>
                </div>
              </div>
            </div>
          </div>

          {/* Quick Maker-Checker Write-Off Strip right below 3-Way Compare */}
          <div className="card" style={{ background: 'var(--surface-subtle)' }}>
            <div className="card-header">
              <div>
                <h2 className="card-title">Xử lý Nhanh Maker-Checker Write-Off (4-Eyes Control)</h2>
                <div className="muted">Bước 1: Maker đề xuất tài khoản chi phí (6425/6418/811/1381) · Bước 2: Checker (≠ Maker) phê duyệt xóa lệch</div>
              </div>
              <Badge text={`Approval: ${d.approvalStatus || 'None'}`} css={d.approvalStatus === 'PendingChecker' ? 'warning' : d.approvalStatus === 'Approved' ? 'success' : 'secondary'} />
            </div>
            <div className="form-grid">
              <Field label="Ghi chú giải quyết / Căn cứ chứng từ">
                <input value={note} onChange={e => setNote(e.target.value)} placeholder="VD: Đã đối chiếu UNC, hạch toán phí NH vào 6425..." />
              </Field>
              <Field label="Tài khoản kế toán Write-Off">
                <select value={glCode} onChange={e => setGlCode(e.target.value)}>
                  <option value="6425">TK 6425 — Chi phí dịch vụ / phí NH</option>
                  <option value="6418">TK 6418 — Chi phí bán hàng / Sàn TMĐT</option>
                  <option value="811">TK 811 — Chi phí khác (xóa nợ nhỏ)</option>
                  <option value="1381">TK 1381 — Tài sản thiếu chờ xử lý</option>
                </select>
              </Field>
              <Field label="Số tiền Write-Off (VND)">
                <input type="number" value={woAmount} onChange={e => setWoAmount(e.target.value)} />
              </Field>
              <Field label="Maker (Đề xuất) / Checker (Duyệt)">
                <div className="row" style={{ gap: 6, flexWrap: 'nowrap' }}>
                  <input value={makerId} onChange={e => setMakerId(e.target.value)} placeholder="Maker ID" />
                  <input value={checkerId} onChange={e => setCheckerId(e.target.value)} placeholder="Checker ID" />
                </div>
              </Field>
            </div>
            {d.status !== 3 && d.status !== 4 && (
              <div className="row" style={{ marginTop: 12 }}>
                <button type="button" className="btn ghost sm" onClick={proposeWo}>1. Đề xuất Write-Off (Maker)</button>
                {d.approvalStatus === 'PendingChecker' && (
                  <>
                    <button type="button" className="btn success sm" onClick={approveWo}>2. Phê duyệt Write-Off (Checker ≠ {d.makerId})</button>
                    <button type="button" className="btn danger sm" onClick={rejectWo}>Từ chối đề xuất</button>
                  </>
                )}
                {(d.status === 1 || d.status === 2) && (
                  <button type="button" className="btn gray sm" onClick={() => transition(4)}>Chuyển thẳng Write-Off TK {glCode}</button>
                )}
              </div>
            )}
          </div>
        </>
      )}

      {tab === 'writeoff' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Quy trình Kiểm soát Maker-Checker Write-Off &amp; Chuyển giai đoạn</h2>
              <div className="muted">Đảm bảo kiểm soát 2 lớp (Maker ≠ Checker) trước khi hạch toán chi phí chênh lệch đối soát</div>
            </div>
            <Badge text={d.approvalStatus || 'None'} css={d.approvalStatus === 'PendingChecker' ? 'warning' : d.approvalStatus === 'Approved' ? 'success' : 'secondary'} />
          </div>
          <div className="dl">
            <div className="dl-item"><span className="k">Maker đề xuất</span><span className="v mono">{d.makerId || '—'}</span></div>
            <div className="dl-item"><span className="k">Checker phê duyệt</span><span className="v mono">{d.checkerId || '—'}</span></div>
            <div className="dl-item"><span className="k">TK GL đề xuất / chốt</span><span className="v mono">{d.writeOffGlCode || d.proposedWriteOffGl || glCode}</span></div>
            <div className="dl-item"><span className="k">Giá trị đề xuất</span><span className="v tnum">{fmtMoney(d.proposedAmount || d.discrepancyAmount)}</span></div>
          </div>
          <div className="form-grid">
            <Field label="Tài khoản kế toán hạch toán Write-Off">
              <select value={glCode} onChange={e => setGlCode(e.target.value)}>
                <option value="6425">TK 6425 — Chi phí dịch vụ / phí NH</option>
                <option value="6418">TK 6418 — Chi phí bán hàng / Sàn TMĐT</option>
                <option value="811">TK 811 — Chi phí khác (xóa nợ nhỏ)</option>
                <option value="1381">TK 1381 — Tài sản thiếu chờ xử lý</option>
              </select>
            </Field>
            <Field label="Số tiền Write-Off (VND)">
              <input type="number" value={woAmount} onChange={e => setWoAmount(e.target.value)} />
            </Field>
            <Field label="Maker ID (Người lập)"><input value={makerId} onChange={e => setMakerId(e.target.value)} /></Field>
            <Field label="Checker ID (Kế toán trưởng duyệt)"><input value={checkerId} onChange={e => setCheckerId(e.target.value)} /></Field>
            <div style={{ gridColumn: '1 / -1' }}>
              <Field label="Diễn giải phương án xử lý / Kết luận đối soát">
                <textarea rows={3} value={note} onChange={e => setNote(e.target.value)} placeholder="Ghi rõ căn cứ đối chiếu biên bản sàn, UNC ngân hàng..." />
              </Field>
            </div>
          </div>
          <div className="row" style={{ marginTop: 14, justifyContent: 'space-between' }}>
            <div className="row">
              {d.status !== 3 && d.status !== 4 && (
                <>
                  <button type="button" className="btn ghost sm" onClick={proposeWo}>1. Đề xuất Write-Off (Maker)</button>
                  {d.approvalStatus === 'PendingChecker' && (
                    <>
                      <button type="button" className="btn success sm" onClick={approveWo}>2. Phê duyệt Write-Off (Checker ≠ {d.makerId})</button>
                      <button type="button" className="btn danger sm" onClick={rejectWo}>Từ chối</button>
                    </>
                  )}
                </>
              )}
            </div>
            <div className="row">
              {d.status === 0 && <button type="button" className="btn sm" onClick={() => transition(1)}>Điều tra (Investigating)</button>}
              {(d.status === 0 || d.status === 1) && <button type="button" className="btn warning sm" onClick={() => transition(2)}>Khiếu nại (Disputed)</button>}
              {d.status === 2 && <button type="button" className="btn ghost sm" onClick={() => transition(1)}>Trả về Điều tra</button>}
              {(d.status === 1 || d.status === 2) && <button type="button" className="btn success sm" onClick={() => transition(3)}>Đóng Giải quyết (Resolved)</button>}
              {d.status === 3 && <button type="button" className="btn ghost sm" onClick={() => transition(1)}>Mở lại điều tra</button>}
            </div>
          </div>
        </div>
      )}

      {tab === 'timeline' && (
        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Nhật ký Xử lý &amp; Trao đổi với Sàn / NVC / Đại lý ({parsedLogs.length})</h2>
          </div>
          <div className="row" style={{ marginBottom: 14 }}>
            <input style={{ flex: 1 }} placeholder="Nhập nội dung trao đổi, mã ticket sàn Shopee/TikTok, kết quả tra soát ngân hàng..." value={comment} onChange={e => setComment(e.target.value)} onKeyDown={e => e.key === 'Enter' && sendComment()} />
            <button type="button" className="btn sm" onClick={sendComment}>Ghi nhật ký</button>
          </div>
          <div className="timeline">
            {parsedLogs.slice().reverse().map((lg, i) => (
              <div key={i} className="tl-item">
                <div className="tl-dot" />
                <div><strong>{lg.action}</strong> · <span className="muted">{lg.actor}</span> · <span className="muted tnum" style={{ fontSize: 11 }}>{fmtDateTime(lg.at)}</span></div>
                {lg.note && <div className="muted" style={{ marginTop: 2 }}>{lg.note}</div>}
              </div>
            ))}
            {parsedLogs.length === 0 && <p className="muted">Chưa có bản ghi trao đổi nào.</p>}
          </div>
        </div>
      )}

      {tab === 'partner' && (
        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Hồ sơ Đối tác liên quan</h2>
            {partner && <button type="button" className="btn sm" onClick={() => nav(`/partners/${partner.id}`)}>Mở Sổ cái Đối tác →</button>}
          </div>
          {partner ? (
            <>
              <div className="dl">
                <div className="dl-item"><span className="k">Mã / Tên</span><span className="v">{partner.code} — {partner.name}</span></div>
                <div className="dl-item"><span className="k">MST / SĐT</span><span className="v mono">{partner.taxCode || '—'} · {partner.phone || '—'}</span></div>
                <div className="dl-item"><span className="k">Dư AR hiện tại</span><span className="v tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(partner.balance)}</span></div>
                <div className="dl-item"><span className="k">Trạng thái</span><span className="v">{partner.status}</span></div>
              </div>
              {partner.aging && <AgingBars a={partner.aging} />}
            </>
          ) : (
            <p className="muted">Phiếu tranh chấp này chưa gắn mã đối tác cụ thể ({d.sourceChannel}).</p>
          )}
        </div>
      )}
    </>
  )
}
