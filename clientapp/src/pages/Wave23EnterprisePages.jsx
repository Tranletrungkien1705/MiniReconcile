import React, { useEffect, useMemo, useState } from 'react'
import { useParams, useNavigate, useSearchParams } from 'react-router-dom'
import { api, fmtDate, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash, Icon, Modal, Pager } from '../components/Ui'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'

export function StatementImporterModal({ onClose, onImported }) {
  const [sourceType, setSourceType] = useState('Bank')
  const [channelCode, setChannelCode] = useState('VCB')
  const [fileName, setFileName] = useState('Bank_Statement_Import.csv')
  const [csvText, setCsvText] = useState('')
  const [res, setRes] = useState(null)
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  const loadSample = (st, ch) => {
    setSourceType(st)
    setChannelCode(ch)
    const today = new Date().toISOString().slice(0, 10)
    if (st === 'Bank') {
      setFileName(`${ch}_SaoKe_112_${today}.csv`)
      setCsvText(`${today},VCB-IMP-9901,68000000,SHOPEE GIAI NGAN SP-INV-2602,SP-INV-2602,DT-SHOPEE\n${today},VCB-IMP-9902,54200000,GHTK CHUYEN KHOAN COD GHTK-COD-12,GHTK-COD-12,VC-GHTK`)
    } else if (st === 'Marketplace') {
      setFileName(`${ch}_QuyetToan_San_${today}.csv`)
      setCsvText(`${today},SP-IMP-8801,80000000,9800000,1200000,69000000,VCB-SP-8801,DT-SHOPEE`)
    } else if (st === 'COD') {
      setFileName(`${ch}_DoiSoat_COD_${today}.csv`)
      setCsvText(`${today},GHTK-IMP-7701,35000000,1200000,0,33800000,TCB-GHTK-7701,VC-GHTK`)
    } else {
      setFileName(`${ch}_Gateway_${today}.csv`)
      setCsvText(`${today},VNPAY-QR-9101,42500000,VNPAY QR THANH TOAN DON B2B TC-B2B-09,TC-B2B-09,DN-B2B-TC`)
    }
  }

  const runImport = async () => {
    setErr(''); setBusy(true)
    try {
      const r = await api.importStatements({ sourceType, channelCode, fileName, csvText, importedBy: 'recon_ops' })
      setRes(r.data)
      onImported?.(r.data)
    } catch (e) { setErr(e.message) }
    finally { setBusy(false) }
  }

  return (
    <Modal title="Nạp Sao kê Đa nguồn (Bank 112 / COD 3PL / Sàn TMĐT / VNPay-MoMo)" wide onClose={onClose} footer={
      <>
        <button type="button" className="btn gray sm" onClick={onClose}>Đóng</button>
        <button type="button" className="btn sm" disabled={busy || !csvText.trim()} onClick={runImport}>
          <Icon name="zap" size={14} /> {busy ? 'Đang băm SHA-256 & nạp...' : 'Chạy Import & Kiểm tra Rò rỉ'}
        </button>
      </>
    }>
      {err && <Flash msg={{ ok: false, text: err }} />}
      {res && (
        <div className="flash ok">
          <strong>Batch {res.batch?.batchNo}:</strong> Đã nạp <strong>{res.importedCount}</strong> dòng · Bỏ trùng SHA-256: <strong>{res.duplicateCount}</strong> · Cảnh báo rò rỉ/SLA: <strong>{res.anomalyCount}</strong>
          {res.alerts?.length > 0 && <div style={{ marginTop: 4 }}>{res.alerts.join(' | ')}</div>}
        </div>
      )}
      <div className="row" style={{ marginBottom: 10 }}>
        <span className="muted">Mẫu nhanh:</span>
        <button type="button" className="btn ghost xs" onClick={() => loadSample('Bank', 'VCB')}>Sao kê NH 112 (VCB)</button>
        <button type="button" className="btn ghost xs" onClick={() => loadSample('Marketplace', 'SHOPEE')}>Sàn Shopee (Kiểm tra rò rỉ phí)</button>
        <button type="button" className="btn ghost xs" onClick={() => loadSample('COD', 'GHTK')}>COD 3PL (GHTK)</button>
        <button type="button" className="btn ghost xs" onClick={() => loadSample('PaymentGateway', 'VNPAY')}>Cổng VNPay QR</button>
      </div>
      <div className="form-grid" style={{ marginBottom: 10 }}>
        <Field label="Loại nguồn dữ liệu">
          <select value={sourceType} onChange={e => setSourceType(e.target.value)}>
            <option value="Bank">Bank (Sao kê Ngân hàng 112)</option>
            <option value="Marketplace">Marketplace (Shopee / TikTok / Lazada)</option>
            <option value="COD">COD (GHTK / GHN / Viettel Post)</option>
            <option value="PaymentGateway">PaymentGateway (VNPay / MoMo)</option>
          </select>
        </Field>
        <Field label="Kênh / Ngân hàng">
          <input value={channelCode} onChange={e => setChannelCode(e.target.value.toUpperCase())} placeholder="VCB / TCB / SHOPEE / GHTK / VNPAY" />
        </Field>
        <div style={{ gridColumn: '1 / -1' }}>
          <Field label="Tên tệp / Batch ghi nhận">
            <input value={fileName} onChange={e => setFileName(e.target.value)} />
          </Field>
        </div>
      </div>
      <Field label="Dữ liệu CSV (Bank/Gateway: Ngày,MãGD,SốTiền,DiễnGiải,SốCT,MãĐT | Sàn/COD: Ngày,MãĐơn,GMV,Phí,Thuế,Net,MãNH,MãĐT)">
        <textarea rows={5} value={csvText} onChange={e => setCsvText(e.target.value)}
          placeholder="Dán dữ liệu CSV hoặc bấm nút Mẫu nhanh ở trên..."
          style={{ width: '100%', fontFamily: 'monospace', fontSize: 12, padding: 8, borderRadius: 8, border: '1px solid var(--border)' }} />
      </Field>
    </Modal>
  )
}

export function ImportBatchesPage({ refreshKey }) {
  const nav = useNavigate()
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [sourceType, setSourceType] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [showImp, setShowImp] = useState(false)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    try {
      const r = await api.importBatches({ sourceType, q, page: p, pageSize: ps })
      setData(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }
  useEffect(() => { load(page, pageSize) }, [sourceType, page, pageSize, refreshKey])

  const rows = data.items || []
  const importExport = useMemo(() => ({
    title: 'Lịch sử Nạp Sao kê Đa nguồn & Chống trùng SHA-256',
    fileNameBase: 'MiniReconcile-ImportBatches',
    onExportExcel: () => api.exportTableExcel({
      title: 'Lịch sử Nạp Sao kê', fileName: 'MiniReconcile-ImportBatches.xlsx',
      headers: ['Mã Lô', 'Nguồn', 'Kênh', 'Tên tệp', 'Tổng dòng', 'Đã nạp', 'Trùng lặp', 'Tổng giá trị', 'SHA-256'],
      rows: rows.map(b => [b.batchNo, b.sourceType, b.channelCode, b.fileName, b.totalRows, b.importedRows, b.duplicateRows, b.totalAmount, b.fileHashSha256])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: 'LỊCH SỬ NẠP SAO KÊ ĐA NGUỒN (SHA-256)', fileName: 'MiniReconcile-ImportBatches.pdf',
      headers: ['Mã Lô', 'Nguồn', 'Kênh', 'Đã nạp', 'Trùng', 'Tổng giá trị'],
      rows: rows.map(b => [b.batchNo, b.sourceType, b.channelCode, String(b.importedRows), String(b.duplicateRows), fmtMoney(b.totalAmount)])
    })
  }), [rows])
  useVinaPageExport(importExport, [importExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Lịch sử Nạp Sao kê Đa nguồn &amp; Chống trùng SHA-256</h1>
            <div className="muted">Theo dõi lô sao kê Ngân hàng 112, Ví Sàn TMĐT, COD 3PL và Cổng thanh toán VNPay/MoMo</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm" onClick={() => setShowImp(true)}><Icon name="plus" size={14} /> Import Sao kê mới</button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ maxWidth: 260 }}>
            <label>Tìm mã lô, kênh, tên file</label>
            <input value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
          </div>
          <div className="f-item" style={{ maxWidth: 190 }}>
            <label>Loại nguồn</label>
            <select value={sourceType} onChange={e => { setSourceType(e.target.value); setPage(1) }}>
              <option value="">— Tất cả —</option>
              <option value="Bank">Bank 112</option>
              <option value="Marketplace">Marketplace</option>
              <option value="COD">COD 3PL</option>
              <option value="PaymentGateway">PaymentGateway</option>
            </select>
          </div>
          <button type="button" className="btn ghost sm" onClick={() => load(1, pageSize)}><Icon name="search" size={14} /> Lọc</button>
        </div>

        <div className="table-wrap">
          <table data-no-row-detail="true">
            <thead><tr><th>Mã lô</th><th>Nguồn / Kênh</th><th>Tệp nguồn</th><th className="right">Tổng / Nạp / Trùng</th><th className="right">Tổng giá trị</th><th>SHA-256 (Prefix)</th><th>Thời điểm</th><th className="right">Thao tác</th></tr></thead>
            <tbody>
              {rows.map(b => (
                <tr key={b.id} className="clickable" data-no-row-detail="true" onClick={() => nav(`/imports/${b.id}`)}>
                  <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{b.batchNo}</td>
                  <td><Badge text={`${b.sourceType} · ${b.channelCode}`} css="primary" /></td>
                  <td>{b.fileName}</td>
                  <td className="right tnum">{b.totalRows} / <strong style={{ color: 'var(--ok)' }}>{b.importedRows}</strong> / <span className="muted">{b.duplicateRows}</span></td>
                  <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(b.totalAmount)}</td>
                  <td className="mono muted">{String(b.fileHashSha256 || '').slice(0, 14)}…</td>
                  <td className="muted">{fmtDateTime(b.importedAt)}</td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <button type="button" className="btn ghost xs" onClick={() => nav(`/imports/${b.id}`)}>Chi tiết →</button>
                  </td>
                </tr>
              ))}
              {rows.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Chưa có lô nạp dữ liệu.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>
      {showImp && <StatementImporterModal onClose={() => setShowImp(false)} onImported={res => { setMsg({ ok: true, text: `Đã nạp ${res.importedCount} dòng (${res.batch?.batchNo})` }); load() }} />}
    </>
  )
}

export function NettingBatchesPage({ refreshKey }) {
  const nav = useNavigate()
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [partners, setPartners] = useState([])
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [modal, setModal] = useState(null)
  const [checkerId, setCheckerId] = useState('chief_acc')
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    try {
      const [r1, r2] = await Promise.all([api.nettingBatches({ q, page: p, pageSize: ps }), api.partners()])
      setData(r1.data)
      setPartners(r2.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }
  useEffect(() => { load(page, pageSize) }, [page, pageSize, refreshKey])

  const approve = async (id) => {
    try {
      const r = await api.approveNettingBatch(id, { checkerId })
      setMsg({ ok: true, text: r.data.msg })
      load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const rows = data.items || []
  const nettingExport = useMemo(() => ({
    title: 'Bù trừ Công nợ Hai chiều (Netting 131 ↔ 331)',
    fileNameBase: 'MiniReconcile-Netting',
    onExportExcel: () => api.exportTableExcel({
      title: 'Cấn trừ Công nợ 131-331', fileName: 'MiniReconcile-Netting.xlsx',
      headers: ['Mã Lô', 'Đối tác', 'Ngày cấn trừ', 'Số tiền 131↔331', 'Trạng thái', 'Maker', 'Checker'],
      rows: rows.map(n => [n.batchNo, n.partnerName, fmtDate(n.nettingDate), n.totalOffsetAmount, n.status, n.makerId, n.checkerId || ''])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: 'BẢNG KÊ CẤN TRỪ CÔNG NỢ HAI CHIỀU (131 ↔ 331)', fileName: 'MiniReconcile-Netting.pdf',
      headers: ['Mã Lô', 'Đối tác', 'Ngày', 'Giá trị cấn trừ', 'Trạng thái', 'Maker / Checker'],
      rows: rows.map(n => [n.batchNo, n.partnerName, fmtDate(n.nettingDate), fmtMoney(n.totalOffsetAmount), n.status, `${n.makerId} / ${n.checkerId || '—'}`])
    })
  }), [rows])
  useVinaPageExport(nettingExport, [nettingExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Bù trừ Công nợ Hai chiều (Netting 131 ↔ 331)</h1>
            <div className="muted">Cấn trừ công nợ với đối tác vừa mua vừa bán / NVC COD &amp; cước vận chuyển theo cơ chế kiểm soát Maker ≠ Checker</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm" onClick={() => setModal({ partnerId: partners[0]?.id || '', amount: 5000000, makerId: 'arap_acc', notes: '' })}><Icon name="plus" size={14} /> Lập đề xuất Cấn trừ</button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ maxWidth: 260 }}>
            <label>Tìm mã lô hoặc đối tác</label>
            <input value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
          </div>
          <div className="f-item" style={{ maxWidth: 220 }}>
            <label>Định danh Checker duyệt</label>
            <input value={checkerId} onChange={e => setCheckerId(e.target.value)} placeholder="chief_acc (khác Maker)" />
          </div>
          <button type="button" className="btn ghost sm" onClick={() => load(1, pageSize)}><Icon name="search" size={14} /> Lọc</button>
        </div>

        <div className="table-wrap">
          <table data-no-row-detail="true">
            <thead><tr><th>Mã Lô</th><th>Đối tác hai chiều</th><th>Ngày</th><th className="right">AR Offset (131)</th><th className="right">AP Offset (331)</th><th>Maker / Checker</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
            <tbody>
              {rows.map(n => (
                <tr key={n.id} className="clickable" data-no-row-detail="true" onClick={() => nav(`/ar/netting/${n.id}`)}>
                  <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{n.batchNo}</td>
                  <td><div style={{ fontWeight: 600 }}>{n.partnerName}</div><div className="muted">{n.notes}</div></td>
                  <td className="muted">{fmtDate(n.nettingDate)}</td>
                  <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(n.arOffsetAmount)}</td>
                  <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(n.apOffsetAmount)}</td>
                  <td className="mono muted">{n.makerId} → {n.checkerId || 'Chờ duyệt'}</td>
                  <td><Badge text={n.status} css={n.status === 'Approved' ? 'success' : 'warning'} /></td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="row" style={{ justifyContent: 'flex-end', gap: 6 }}>
                      {n.status !== 'Approved' && <button type="button" className="btn success xs" onClick={() => approve(n.id)}>Duyệt (Checker)</button>}
                      <button type="button" className="btn ghost xs" onClick={() => nav(`/ar/netting/${n.id}`)}>Chi tiết →</button>
                    </div>
                  </td>
                </tr>
              ))}
              {rows.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Chưa có chứng từ cấn trừ.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {modal && (
        <Modal title="Lập đề xuất Bù trừ Công nợ 131 ↔ 331 (Maker)" onClose={() => setModal(null)} footer={
          <>
            <button type="button" className="btn gray sm" onClick={() => setModal(null)}>Hủy</button>
            <button type="button" className="btn sm" onClick={async () => {
              try {
                const r = await api.createNettingBatch({ partnerId: Number(modal.partnerId), amount: Number(modal.amount), makerId: modal.makerId, notes: modal.notes })
                setMsg({ ok: true, text: r.data.msg }); setModal(null); load()
              } catch (e) { setMsg({ ok: false, text: e.message }) }
            }}>Gửi đề xuất Cấn trừ</button>
          </>
        }>
          <div className="form-grid">
            <Field label="Đối tác *">
              <select value={modal.partnerId} onChange={e => setModal({ ...modal, partnerId: e.target.value })}>
                <option value="">— Chọn đối tác —</option>
                {partners.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name} ({p.direction})</option>)}
              </select>
            </Field>
            <Field label="Số tiền cấn trừ (VND) *"><input type="number" value={modal.amount} onChange={e => setModal({ ...modal, amount: e.target.value })} /></Field>
            <Field label="Người lập (Maker)"><input value={modal.makerId} onChange={e => setModal({ ...modal, makerId: e.target.value })} /></Field>
            <Field label="Ghi chú biên bản"><input value={modal.notes} onChange={e => setModal({ ...modal, notes: e.target.value })} /></Field>
          </div>
        </Modal>
      )}
    </>
  )
}

export function PortalConfirmPage() {
  const { token: urlToken } = useParams()
  const nav = useNavigate()
  const [token, setToken] = useState(urlToken || 'PORTAL-GP-202601')
  const [view, setView] = useState(null)
  const [otp, setOtp] = useState('')
  const [note, setNote] = useState('')
  const [msg, setMsg] = useState(null)

  const loadToken = async (tok) => {
    if (!tok) return
    try {
      const r = await api.portalStatement(tok)
      setView(r.data)
      setMsg(null)
    } catch (e) { setView(null); setMsg({ ok: false, text: e.message }) }
  }

  useEffect(() => {
    const active = urlToken || token
    setToken(active)
    loadToken(active)
  }, [urlToken])

  const submitPortal = async (confirmFlag) => {
    try {
      const r = await api.respondPortal(token, { otpCode: otp, confirm: confirmFlag, disputeNote: note })
      setView(r.data.data)
      setMsg({ ok: true, text: r.data.msg })
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const portalExport = useMemo(() => ({
    title: view?.statementNo ? `Cổng OTP Đối tác · ${view.statementNo}` : 'Cổng Xác nhận Công nợ Đối tác (Zero-Login OTP)',
    fileNameBase: view?.statementNo ? `MiniReconcile-Portal-${view.statementNo}` : 'MiniReconcile-Portal-OTP',
    onExportExcel: () => api.exportTableExcel({
      title: view?.statementNo ? `Đối soát ${view.statementNo}` : 'Portal Xác nhận Công nợ',
      fileName: `${view?.statementNo || 'MiniReconcile-Portal'}.xlsx`,
      headers: ['Ngày CT', 'Số chứng từ', 'Nghiệp vụ', 'Số tiền (VND)', 'Diễn giải'],
      rows: (view?.lines || []).map(l => [fmtDate(l.entryDate), l.docNo, l.typeText, l.amount || 0, l.note || ''])
    }),
    onExportPdf: () => view?.statementId
      ? api.exportConfirmationLetterPdf({ statementId: view.statementId })
      : api.exportTablePdf({
          title: 'CỔNG XÁC NHẬN CÔNG NỢ ĐỐI TÁC',
          fileName: 'MiniReconcile-Portal.pdf',
          headers: ['Ngày CT', 'Số chứng từ', 'Nghiệp vụ', 'Số tiền', 'Diễn giải'],
          rows: []
        })
  }), [view])
  useVinaPageExport(portalExport, [portalExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Cổng Xác nhận Công nợ Đối tác Không Cần Đăng nhập (Zero-Login OTP Portal)</h1>
            <div className="muted">Đối tác mở link an toàn + nhập OTP 6 số để Xác nhận khớp số dư hoặc Khiếu nại trực tiếp</div>
          </div>
          <div className="row">
            <button type="button" className="btn ghost xs" onClick={() => { nav('/portal/PORTAL-GP-202601'); setOtp('482910') }}>Mẫu: GP (OTP 482910)</button>
            <button type="button" className="btn ghost xs" onClick={() => { nav('/portal/PORTAL-GHTK-202601'); setOtp('739150') }}>Mẫu: GHTK (OTP 739150)</button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ maxWidth: 320 }}>
            <label>Mã Token xác nhận Portal</label>
            <input value={token} onChange={e => setToken(e.target.value)} />
          </div>
          <button type="button" className="btn sm" onClick={() => loadToken(token)}>Tải Bảng đối soát</button>
        </div>

        {view && (
          <>
            <div className="dl" style={{ marginBottom: 14 }}>
              <div className="dl-item"><span className="k">Đơn vị phát hành</span><span className="v">{view.orgName} (MST: {view.orgTaxCode || '—'})</span></div>
              <div className="dl-item"><span className="k">Đối tác nhận</span><span className="v">{view.partnerCode} — {view.partnerName}</span></div>
              <div className="dl-item"><span className="k">Số bảng đối soát</span><span className="v mono">{view.statementNo}</span></div>
              <div className="dl-item"><span className="k">Trạng thái</span><span className="v"><Badge text={`${view.statementStatusText} · Token: ${view.tokenStatus}`} css={view.tokenStatus === 'Confirmed' ? 'success' : view.tokenStatus === 'Disputed' ? 'danger' : 'info'} /></span></div>
              <div className="dl-item"><span className="k">Dư đầu kỳ</span><span className="v tnum">{fmtMoney(view.openingBalance)}</span></div>
              <div className="dl-item"><span className="k">Phát sinh Nợ / Có</span><span className="v tnum">{fmtMoney(view.totalDebit)} / {fmtMoney(view.totalCredit)}</span></div>
              <div className="dl-item"><span className="k">Số dư cuối kỳ</span><span className="v tnum" style={{ color: 'var(--brand)', fontWeight: 800 }}>{fmtMoney(view.closingBalance)}</span></div>
              <div className="dl-item"><span className="k">Hiệu lực đến</span><span className="v muted">{fmtDateTime(view.expiresAt)}</span></div>
            </div>

            <div className="table-wrap" style={{ marginBottom: 14 }}>
              <table>
                <thead><tr><th>Ngày CT</th><th>Số chứng từ</th><th>Nghiệp vụ</th><th className="right">Số tiền</th><th>Diễn giải</th></tr></thead>
                <tbody>
                  {(view.lines || []).map(l => (
                    <tr key={l.id}>
                      <td>{fmtDate(l.entryDate)}</td>
                      <td className="mono">{l.docNo}</td>
                      <td>{l.typeText}</td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.amount)}</td>
                      <td className="muted">{l.note || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            {view.tokenStatus === 'Active' ? (
              <div className="card" style={{ background: 'var(--surface-subtle)', marginBottom: 0 }}>
                <div className="form-grid" style={{ alignItems: 'flex-end' }}>
                  <Field label="Mã OTP 6 số *"><input value={otp} onChange={e => setOtp(e.target.value)} placeholder="VD: 482910" maxLength={6} /></Field>
                  <Field label="Ghi chú nếu có chênh lệch / khiếu nại"><input value={note} onChange={e => setNote(e.target.value)} placeholder="Để trống nếu số dư hoàn toàn khớp..." /></Field>
                  <div className="row">
                    <button type="button" className="btn success sm" onClick={() => submitPortal(true)}>Xác nhận Khớp Số dư</button>
                    <button type="button" className="btn danger sm" onClick={() => submitPortal(false)}>Báo Lệch / Khiếu nại</button>
                  </div>
                </div>
              </div>
            ) : (
              <div className="flash ok">Đã ghi nhận phản hồi đối tác lúc {fmtDateTime(view.confirmedAt)} · Trạng thái: {view.tokenStatus}</div>
            )}
          </>
        )}
      </div>
    </>
  )
}

export function ChannelsLogisticsMasterPage({ refreshKey }) {
  const [searchParams, setSearchParams] = useSearchParams()
  const [tab, setTab] = useState(searchParams.get('tab') || 'bank')
  useEffect(() => {
    const t = searchParams.get('tab')
    if (t && ['bank', 'mkt', 'cod'].includes(t)) setTab(t)
  }, [searchParams])
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [modal, setModal] = useState(null)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    try {
      const fn = tab === 'bank' ? api.bankAccounts : tab === 'mkt' ? api.marketplaceChannels : api.shippingCarriers
      const r = await fn({ q, page: p, pageSize: ps })
      setData(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }
  useEffect(() => { load(page, pageSize) }, [tab, page, pageSize, refreshKey])

  const rows = data.items || []
  const openCreate = () => {
    if (tab === 'bank') setModal({ code: '', accountName: '', bankBin: '970436', bankName: 'Vietcombank', accountNumber: '', accountType: 'Bank', openingBalance: 0, lastStatementBalance: 0, glAccountCode: '1121', vietQrEnabled: true, isActive: true })
    else if (tab === 'mkt') setModal({ channelCode: 'SHOPEE', shopCode: '', shopName: '', settlementBankCode: 'VCB', payoutCycleDays: 7, commissionPct: 4.0, paymentFeePct: 2.5, serviceFeePct: 1.5, withholdVatPct: 1.0, withholdPitPct: 0.5, isActive: true })
    else setModal({ carrierCode: '', carrierName: '', codCycleType: 'T+3', codSlaDays: 3, codFeePct: 1.0, minCodFee: 15000, returnFeePct: 50, isActive: true })
  }

  const saveModal = async () => {
    try {
      let r
      if (tab === 'bank') {
        const p = { ...modal, openingBalance: Number(modal.openingBalance) || 0, lastStatementBalance: Number(modal.lastStatementBalance) || 0 }
        r = modal.id ? await api.updateBankAccount(modal.id, p) : await api.createBankAccount(p)
      } else if (tab === 'mkt') {
        const p = { ...modal, payoutCycleDays: Number(modal.payoutCycleDays) || 7, commissionPct: Number(modal.commissionPct) || 0, paymentFeePct: Number(modal.paymentFeePct) || 0, serviceFeePct: Number(modal.serviceFeePct) || 0, withholdVatPct: Number(modal.withholdVatPct) || 1, withholdPitPct: Number(modal.withholdPitPct) || 0.5 }
        r = modal.id ? await api.updateMarketplaceChannel(modal.id, p) : await api.createMarketplaceChannel(p)
      } else {
        const p = { ...modal, codSlaDays: Number(modal.codSlaDays) || 3, codFeePct: Number(modal.codFeePct) || 1, minCodFee: Number(modal.minCodFee) || 0, returnFeePct: Number(modal.returnFeePct) || 0 }
        r = modal.id ? await api.updateShippingCarrier(modal.id, p) : await api.createShippingCarrier(p)
      }
      setMsg({ ok: true, text: r.data.msg }); setModal(null); load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const delRow = async (row) => {
    if (!confirm('Xóa bản ghi này?')) return
    try {
      const r = tab === 'bank' ? await api.deleteBankAccount(row.id) : tab === 'mkt' ? await api.deleteMarketplaceChannel(row.id) : await api.deleteShippingCarrier(row.id)
      setMsg({ ok: true, text: r.data.msg }); load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const channelsExport = useMemo(() => {
    const labelMap = { bank: 'Tài khoản Ngân hàng 112', mkt: 'Kênh Sàn TMĐT (NĐ 117)', cod: 'Đơn vị Vận chuyển COD' }
    return {
      title: `Danh mục ${labelMap[tab] || tab}`,
      fileNameBase: `MiniReconcile-Master-${tab}`,
      onExportExcel: () => api.exportTableExcel({
        title: labelMap[tab] || tab, fileName: `MiniReconcile-Master-${tab}.xlsx`,
        headers: tab === 'bank' ? ['Mã', 'Tên TK', 'Ngân hàng', 'Số TK', 'TK KT', 'Dư Sao kê'] : tab === 'mkt' ? ['Sàn', 'Mã Shop', 'Tên Shop', 'Hoa hồng%', 'TT%', 'DV%'] : ['Mã NVC', 'Tên NVC', 'Chu kỳ COD', 'SLA (ngày)', 'Phí COD%'],
        rows: rows.map(r => tab === 'bank' ? [r.code, r.accountName, r.bankName, r.accountNumber, r.glAccountCode, r.lastStatementBalance] : tab === 'mkt' ? [r.channelCode, r.shopCode, r.shopName, r.commissionPct, r.paymentFeePct, r.serviceFeePct] : [r.carrierCode, r.carrierName, r.codCycleType, r.codSlaDays, r.codFeePct])
      }),
      onExportPdf: () => api.exportTablePdf({
        title: `DANH MỤC ${(labelMap[tab] || tab).toUpperCase()}`, fileName: `MiniReconcile-Master-${tab}.pdf`,
        headers: tab === 'bank' ? ['Mã', 'Ngân hàng', 'Số TK', 'Số dư'] : tab === 'mkt' ? ['Sàn', 'Shop', 'Hoa hồng%', 'NĐ117%'] : ['Mã NVC', 'Tên', 'Chu kỳ', 'SLA'],
        rows: rows.map(r => tab === 'bank' ? [r.code, r.bankName, r.accountNumber, fmtMoney(r.lastStatementBalance)] : tab === 'mkt' ? [r.channelCode, r.shopName, `${r.commissionPct}%`, `${r.withholdVatPct + r.withholdPitPct}%`] : [r.carrierCode, r.carrierName, r.codCycleType, `T+${r.codSlaDays}`])
      })
    }
  }, [tab, rows])
  useVinaPageExport(channelsExport, [channelsExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Danh mục Ngân hàng 112, Sàn TMĐT (NĐ 117) &amp; Đơn vị Vận chuyển COD</h1>
            <div className="muted">Cấu hình tài khoản đối soát, biểu phí hợp đồng sàn để phát hiện rò rỉ phí &amp; SLA giữ tiền COD 3PL</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm" onClick={openCreate}><Icon name="plus" size={14} /> Thêm mới</button>
          </div>
        </div>

        <div className="row" style={{ marginBottom: 12 }}>
          <button type="button" className={`btn sm ${tab === 'bank' ? '' : 'ghost'}`} onClick={() => { setTab('bank'); setPage(1) }}>Ngân hàng 112 &amp; Ví</button>
          <button type="button" className={`btn sm ${tab === 'mkt' ? '' : 'ghost'}`} onClick={() => { setTab('mkt'); setPage(1) }}>Kênh Sàn TMĐT</button>
          <button type="button" className={`btn sm ${tab === 'cod' ? '' : 'ghost'}`} onClick={() => { setTab('cod'); setPage(1) }}>Đơn vị Vận chuyển COD</button>
          <input style={{ maxWidth: 240, marginLeft: 'auto' }} placeholder="Tìm kiếm..." value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        </div>

        <div className="table-wrap">
          {tab === 'bank' && (
            <table>
              <thead><tr><th>Mã</th><th>Tên tài khoản &amp; NH</th><th>Số tài khoản / BIN</th><th>Loại / TK KT</th><th className="right">Dư đầu kỳ</th><th className="right">Số dư Sao kê cuối</th><th>VietQR</th><th className="right">Thao tác</th></tr></thead>
              <tbody>
                {rows.map(b => (
                  <tr key={b.id}>
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{b.code}</td>
                    <td><strong>{b.accountName}</strong><div className="muted">{b.bankName}</div></td>
                    <td className="mono">{b.accountNumber} · BIN {b.bankBin}</td>
                    <td><Badge text={b.accountType} css="primary" /> <span className="mono">TK {b.glAccountCode}</span></td>
                    <td className="right tnum">{fmtMoney(b.openingBalance)}</td>
                    <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(b.lastStatementBalance)}</td>
                    <td><Badge text={b.vietQrEnabled ? 'VietQR On' : 'Tắt'} css={b.vietQrEnabled ? 'success' : 'secondary'} /></td>
                    <td className="right">
                      <button type="button" className="btn gray xs" onClick={() => setModal({ ...b })}><Icon name="edit" size={12} /></button>{' '}
                      <button type="button" className="btn gray xs" onClick={() => delRow(b)}><Icon name="trash" size={12} /></button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          {tab === 'mkt' && (
            <table>
              <thead><tr><th>Mã Shop</th><th>Sàn &amp; Tên Gian hàng</th><th className="right">Chu kỳ TT</th><th className="right">Hoa hồng (%)</th><th className="right">Phí TT (%)</th><th className="right">PiShip/DV (%)</th><th className="right">Thuế NĐ117</th><th className="right">Thao tác</th></tr></thead>
              <tbody>
                {rows.map(m => (
                  <tr key={m.id}>
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{m.shopCode}</td>
                    <td><Badge text={m.channelCode} css="info" /> <strong>{m.shopName}</strong></td>
                    <td className="right tnum">T+{m.payoutCycleDays}</td>
                    <td className="right tnum">{m.commissionPct}%</td>
                    <td className="right tnum">{m.paymentFeePct}%</td>
                    <td className="right tnum">{m.serviceFeePct}%</td>
                    <td className="right tnum">{m.withholdVatPct}% VAT + {m.withholdPitPct}% TNCN</td>
                    <td className="right">
                      <button type="button" className="btn gray xs" onClick={() => setModal({ ...m })}><Icon name="edit" size={12} /></button>{' '}
                      <button type="button" className="btn gray xs" onClick={() => delRow(m)}><Icon name="trash" size={12} /></button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          {tab === 'cod' && (
            <table>
              <thead><tr><th>Mã NVC</th><th>Đơn vị vận chuyển</th><th>Chu kỳ COD</th><th className="right">SLA (ngày)</th><th className="right">Phí COD (%)</th><th className="right">Phí tối thiểu</th><th className="right">Phí hoàn (%)</th><th className="right">Thao tác</th></tr></thead>
              <tbody>
                {rows.map(c => (
                  <tr key={c.id}>
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{c.carrierCode}</td>
                    <td><strong>{c.carrierName}</strong></td>
                    <td><Badge text={c.codCycleType} css="primary" /></td>
                    <td className="right tnum">T+{c.codSlaDays}</td>
                    <td className="right tnum">{c.codFeePct}%</td>
                    <td className="right tnum">{fmtMoney(c.minCodFee)}</td>
                    <td className="right tnum">{c.returnFeePct}%</td>
                    <td className="right">
                      <button type="button" className="btn gray xs" onClick={() => setModal({ ...c })}><Icon name="edit" size={12} /></button>{' '}
                      <button type="button" className="btn gray xs" onClick={() => delRow(c)}><Icon name="trash" size={12} /></button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {modal && (
        <Modal title={modal.id ? 'Cập nhật danh mục' : 'Thêm mới danh mục'} wide onClose={() => setModal(null)} footer={
          <><button type="button" className="btn gray sm" onClick={() => setModal(null)}>Hủy</button><button type="button" className="btn sm" onClick={saveModal}>Lưu cấu hình</button></>
        }>
          {tab === 'bank' && (
            <div className="form-grid">
              <Field label="Mã TK *"><input value={modal.code} onChange={e => setModal({ ...modal, code: e.target.value })} /></Field>
              <Field label="Tên tài khoản *"><input value={modal.accountName} onChange={e => setModal({ ...modal, accountName: e.target.value })} /></Field>
              <Field label="Ngân hàng"><input value={modal.bankName} onChange={e => setModal({ ...modal, bankName: e.target.value })} /></Field>
              <Field label="Số tài khoản"><input value={modal.accountNumber} onChange={e => setModal({ ...modal, accountNumber: e.target.value })} /></Field>
              <Field label="Loại"><select value={modal.accountType} onChange={e => setModal({ ...modal, accountType: e.target.value })}><option value="Bank">Bank 112</option><option value="PaymentGateway">PaymentGateway</option><option value="EWallet">EWallet</option></select></Field>
              <Field label="TK kế toán"><input value={modal.glAccountCode} onChange={e => setModal({ ...modal, glAccountCode: e.target.value })} /></Field>
              <Field label="Số dư đầu kỳ"><input type="number" value={modal.openingBalance} onChange={e => setModal({ ...modal, openingBalance: e.target.value })} /></Field>
              <Field label="Số dư Sao kê cuối"><input type="number" value={modal.lastStatementBalance} onChange={e => setModal({ ...modal, lastStatementBalance: e.target.value })} /></Field>
            </div>
          )}
          {tab === 'mkt' && (
            <div className="form-grid">
              <Field label="Sàn"><select value={modal.channelCode} onChange={e => setModal({ ...modal, channelCode: e.target.value })}><option value="SHOPEE">SHOPEE</option><option value="TIKTOK">TIKTOK</option><option value="LAZADA">LAZADA</option></select></Field>
              <Field label="Mã Shop *"><input value={modal.shopCode} onChange={e => setModal({ ...modal, shopCode: e.target.value })} /></Field>
              <Field label="Tên Gian hàng *"><input value={modal.shopName} onChange={e => setModal({ ...modal, shopName: e.target.value })} /></Field>
              <Field label="Chu kỳ giải ngân (ngày)"><input type="number" value={modal.payoutCycleDays} onChange={e => setModal({ ...modal, payoutCycleDays: e.target.value })} /></Field>
              <Field label="Hoa hồng (%)"><input type="number" step="0.01" value={modal.commissionPct} onChange={e => setModal({ ...modal, commissionPct: e.target.value })} /></Field>
              <Field label="Phí thanh toán (%)"><input type="number" step="0.01" value={modal.paymentFeePct} onChange={e => setModal({ ...modal, paymentFeePct: e.target.value })} /></Field>
              <Field label="Phí dịch vụ / PiShip (%)"><input type="number" step="0.01" value={modal.serviceFeePct} onChange={e => setModal({ ...modal, serviceFeePct: e.target.value })} /></Field>
              <Field label="Thuế VAT NĐ117 (%)"><input type="number" step="0.01" value={modal.withholdVatPct} onChange={e => setModal({ ...modal, withholdVatPct: e.target.value })} /></Field>
            </div>
          )}
          {tab === 'cod' && (
            <div className="form-grid">
              <Field label="Mã NVC *"><input value={modal.carrierCode} onChange={e => setModal({ ...modal, carrierCode: e.target.value })} /></Field>
              <Field label="Tên NVC *"><input value={modal.carrierName} onChange={e => setModal({ ...modal, carrierName: e.target.value })} /></Field>
              <Field label="Chu kỳ đối soát"><input value={modal.codCycleType} onChange={e => setModal({ ...modal, codCycleType: e.target.value })} /></Field>
              <Field label="Cam kết SLA (ngày)"><input type="number" value={modal.codSlaDays} onChange={e => setModal({ ...modal, codSlaDays: e.target.value })} /></Field>
              <Field label="Phí thu hộ (%)"><input type="number" step="0.01" value={modal.codFeePct} onChange={e => setModal({ ...modal, codFeePct: e.target.value })} /></Field>
              <Field label="Phí tối thiểu (VND)"><input type="number" value={modal.minCodFee} onChange={e => setModal({ ...modal, minCodFee: e.target.value })} /></Field>
            </div>
          )}
        </Modal>
      )}
    </>
  )
}

export function TermsReasonsPeriodsAuditPage({ refreshKey }) {
  const [searchParams, setSearchParams] = useSearchParams()
  const [tab, setTab] = useState(searchParams.get('tab') || 'periods')
  useEffect(() => {
    const t = searchParams.get('tab')
    if (t && ['periods', 'terms', 'reasons', 'audit'].includes(t)) setTab(t)
  }, [searchParams])
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [modal, setModal] = useState(null)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    try {
      const fn = tab === 'periods' ? api.fiscalPeriods : tab === 'terms' ? api.paymentTerms : tab === 'reasons' ? api.varianceReasons : api.auditLogs
      const r = await fn({ q, page: p, pageSize: ps })
      setData(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }
  useEffect(() => { load(page, pageSize) }, [tab, page, pageSize, refreshKey])

  const closePeriod = async (id, toStatus) => {
    const reason = toStatus === 'Open' ? prompt('Nhập lý do mở khóa kỳ kiểm toán:') : `Khóa kỳ ${toStatus}`
    if (toStatus === 'Open' && !reason) return
    try {
      const r = await api.closeFiscalPeriod(id, { toStatus, actor: 'chief_acc', reason })
      setMsg({ ok: true, text: r.data.msg }); load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const rows = data.items || []
  const govExport = useMemo(() => {
    const tabTitle = { periods: 'Kỳ Khóa sổ', terms: 'Điều khoản Thanh toán', reasons: 'Mã Lý do Lệch', audit: 'Nhật ký Audit Log' }[tab] || tab
    return {
      title: `Quản trị: ${tabTitle}`,
      fileNameBase: `MiniReconcile-${tab}`,
      onExportExcel: () => api.exportTableExcel({
        title: tabTitle, fileName: `MiniReconcile-${tab}.xlsx`,
        headers: tab === 'periods' ? ['Kỳ', 'Từ ngày', 'Đến ngày', 'Trạng thái', 'Người khóa'] : tab === 'terms' ? ['Mã', 'Tên', 'Số ngày', 'Ân hạn', 'Phạt %/năm'] : tab === 'reasons' ? ['Mã lý do', 'Tên lý do', 'Nhóm', 'TK mặc định', 'SLA (h)'] : ['Thời điểm', 'Thực thể', 'Mã CT', 'Hành động', 'Chi tiết', 'Người thực hiện'],
        rows: rows.map(r => tab === 'periods' ? [r.periodCode, fmtDate(r.fromDate), fmtDate(r.toDate), r.status, r.lockedBy || ''] : tab === 'terms' ? [r.code, r.name, r.netDays, r.graceDays, r.latePenaltyAnnualPct] : tab === 'reasons' ? [r.code, r.name, r.category, r.defaultGlAccount, r.slaHours] : [fmtDateTime(r.createdAt), r.entityName, r.recordId, r.action, r.details, r.actor])
      }),
      onExportPdf: () => api.exportTablePdf({
        title: `BÁO CÁO QUẢN TRỊ: ${tabTitle.toUpperCase()}`, fileName: `MiniReconcile-${tab}.pdf`,
        headers: tab === 'periods' ? ['Kỳ', 'Từ ngày', 'Đến ngày', 'Trạng thái'] : tab === 'terms' ? ['Mã', 'Tên điều khoản', 'Net Days', 'Phạt%/năm'] : tab === 'reasons' ? ['Mã', 'Diễn giải', 'TK', 'SLA'] : ['Thời điểm', 'Thực thể', 'Hành động', 'Chi tiết'],
        rows: rows.map(r => tab === 'periods' ? [r.periodCode, fmtDate(r.fromDate), fmtDate(r.toDate), r.status] : tab === 'terms' ? [r.code, r.name, `${r.netDays}N`, `${r.latePenaltyAnnualPct}%`] : tab === 'reasons' ? [r.code, r.name, r.defaultGlAccount, `${r.slaHours}h`] : [fmtDateTime(r.createdAt), r.entityName, r.action, r.details])
      })
    }
  }, [tab, rows])
  useVinaPageExport(govExport, [govExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Quản trị Kỳ Khóa sổ, Điều khoản TT, Mã Lý do Lệch &amp; Nhật ký xử lý</h1>
            <div className="muted">Kiểm soát khóa sổ đối soát Open / SoftClosed / HardClosed, điều khoản tín dụng và truy vết bất biến</div>
          </div>
          <div className="row">
            {tab !== 'audit' && (
              <button type="button" className="btn sm" onClick={() => {
                if (tab === 'periods') setModal({ periodCode: new Date().toISOString().slice(0, 7), fiscalYear: new Date().getFullYear(), fromDate: new Date().toISOString().slice(0, 8) + '01', toDate: new Date().toISOString().slice(0, 10) })
                else if (tab === 'terms') setModal({ code: '', name: '', netDays: 30, graceDays: 3, earlyPayDiscountPct: 0, latePenaltyAnnualPct: 12, isActive: true })
                else setModal({ code: '', name: '', category: 'Dispute', defaultGlAccount: '6425', approvalThresholdAmount: 500000, slaHours: 48, isActive: true })
              }}><Icon name="plus" size={14} /> Thêm mới</button>
            )}
          </div>
        </div>

        <div className="row" style={{ marginBottom: 12 }}>
          <button type="button" className={`btn sm ${tab === 'periods' ? '' : 'ghost'}`} onClick={() => { setTab('periods'); setPage(1) }}>Kỳ Khóa sổ</button>
          <button type="button" className={`btn sm ${tab === 'terms' ? '' : 'ghost'}`} onClick={() => { setTab('terms'); setPage(1) }}>Điều khoản TT</button>
          <button type="button" className={`btn sm ${tab === 'reasons' ? '' : 'ghost'}`} onClick={() => { setTab('reasons'); setPage(1) }}>Mã Lý do Lệch</button>
          <button type="button" className={`btn sm ${tab === 'audit' ? '' : 'ghost'}`} onClick={() => { setTab('audit'); setPage(1) }}>Nhật ký Audit Log</button>
          <input style={{ maxWidth: 240, marginLeft: 'auto' }} placeholder="Lọc nhanh..." value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        </div>

        <div className="table-wrap">
          {tab === 'periods' && (
            <table>
              <thead><tr><th>Mã kỳ</th><th>Từ ngày – Đến ngày</th><th>Trạng thái khóa sổ</th><th>Người khóa / Ghi chú</th><th className="right">Thao tác</th></tr></thead>
              <tbody>
                {rows.map(p => (
                  <tr key={p.id}>
                    <td className="mono" style={{ fontWeight: 700 }}>{p.periodCode}</td>
                    <td>{fmtDate(p.fromDate)} – {fmtDate(p.toDate)}</td>
                    <td><Badge text={p.status} css={p.status === 'HardClosed' ? 'danger' : p.status === 'SoftClosed' ? 'warning' : 'success'} /></td>
                    <td className="muted">{p.lockedBy || '—'} {p.unlockReason ? `· ${p.unlockReason}` : ''}</td>
                    <td className="right">
                      <div className="row" style={{ justifyContent: 'flex-end', gap: 4 }}>
                        {p.status === 'Open' && <button type="button" className="btn warning xs" onClick={() => closePeriod(p.id, 'SoftClosed')}>Khóa mềm</button>}
                        {p.status !== 'HardClosed' && <button type="button" className="btn danger xs" onClick={() => closePeriod(p.id, 'HardClosed')}>Khóa cứng</button>}
                        {p.status !== 'Open' && <button type="button" className="btn ghost xs" onClick={() => closePeriod(p.id, 'Open')}>Mở lại</button>}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          {tab === 'terms' && (
            <table>
              <thead><tr><th>Mã</th><th>Tên điều khoản</th><th className="right">Hạn (ngày)</th><th className="right">Ân hạn</th><th className="right">CK sớm</th><th className="right">Phạt trễ/năm</th><th className="right">Thao tác</th></tr></thead>
              <tbody>
                {rows.map(t => (
                  <tr key={t.id}>
                    <td className="mono" style={{ fontWeight: 700 }}>{t.code}</td>
                    <td><strong>{t.name}</strong> {t.isDefault && <Badge text="Mặc định" css="primary" />}</td>
                    <td className="right tnum">{t.netDays} ngày</td>
                    <td className="right tnum">{t.graceDays} ngày</td>
                    <td className="right tnum">{t.earlyPayDiscountPct}%</td>
                    <td className="right tnum">{t.latePenaltyAnnualPct}%</td>
                    <td className="right">
                      <button type="button" className="btn gray xs" onClick={() => setModal({ ...t })}><Icon name="edit" size={12} /></button>{' '}
                      <button type="button" className="btn gray xs" onClick={async () => { await api.deletePaymentTerm(t.id); load() }}><Icon name="trash" size={12} /></button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          {tab === 'reasons' && (
            <table>
              <thead><tr><th>Mã</th><th>Diễn giải lý do chênh lệch</th><th>Nhóm</th><th>TK mặc định</th><th className="right">Ngưỡng duyệt</th><th className="right">SLA (h)</th><th className="right">Thao tác</th></tr></thead>
              <tbody>
                {rows.map(r => (
                  <tr key={r.id}>
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{r.code}</td>
                    <td>{r.name}</td>
                    <td><Badge text={r.category} css="primary" /></td>
                    <td className="mono">TK {r.defaultGlAccount}</td>
                    <td className="right tnum">{fmtMoney(r.approvalThresholdAmount)}</td>
                    <td className="right tnum">{r.slaHours}h</td>
                    <td className="right">
                      <button type="button" className="btn gray xs" onClick={() => setModal({ ...r })}><Icon name="edit" size={12} /></button>{' '}
                      <button type="button" className="btn gray xs" onClick={async () => { await api.deleteVarianceReason(r.id); load() }}><Icon name="trash" size={12} /></button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          {tab === 'audit' && (
            <table>
              <thead><tr><th>Thời điểm</th><th>Thực thể</th><th>Chứng từ / Mã</th><th>Hành động</th><th>Chi tiết kiểm toán</th><th>Tài khoản</th></tr></thead>
              <tbody>
                {rows.map(a => (
                  <tr key={a.id}>
                    <td className="muted tnum">{fmtDateTime(a.createdAt)}</td>
                    <td><Badge text={a.entityName} css="secondary" /></td>
                    <td className="mono" style={{ fontWeight: 700 }}>{a.recordId}</td>
                    <td className="mono" style={{ color: 'var(--brand)' }}>{a.action}</td>
                    <td>{a.details}</td>
                    <td className="mono">{a.actor}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {modal && (
        <Modal title="Thêm / Cập nhật danh mục quản trị" onClose={() => setModal(null)} footer={
          <><button type="button" className="btn gray sm" onClick={() => setModal(null)}>Hủy</button><button type="button" className="btn sm" onClick={async () => {
            try {
              let r
              if (tab === 'periods') r = await api.createFiscalPeriod(modal)
              else if (tab === 'terms') { const p = { ...modal, netDays: Number(modal.netDays) || 30, graceDays: Number(modal.graceDays) || 0, latePenaltyAnnualPct: Number(modal.latePenaltyAnnualPct) || 0 }; r = modal.id ? await api.updatePaymentTerm(modal.id, p) : await api.createPaymentTerm(p) }
              else { const p = { ...modal, approvalThresholdAmount: Number(modal.approvalThresholdAmount) || 0, slaHours: Number(modal.slaHours) || 48 }; r = modal.id ? await api.updateVarianceReason(modal.id, p) : await api.createVarianceReason(p) }
              setMsg({ ok: true, text: r.data.msg }); setModal(null); load()
            } catch (e) { setMsg({ ok: false, text: e.message }) }
          }}>Lưu</button></>
        }>
          {tab === 'periods' && (
            <div className="form-grid">
              <Field label="Mã kỳ (YYYY-MM)"><input value={modal.periodCode} onChange={e => setModal({ ...modal, periodCode: e.target.value })} /></Field>
              <Field label="Năm tài chính"><input type="number" value={modal.fiscalYear} onChange={e => setModal({ ...modal, fiscalYear: Number(e.target.value) })} /></Field>
              <Field label="Từ ngày"><input type="date" value={modal.fromDate} onChange={e => setModal({ ...modal, fromDate: e.target.value })} /></Field>
              <Field label="Đến ngày"><input type="date" value={modal.toDate} onChange={e => setModal({ ...modal, toDate: e.target.value })} /></Field>
            </div>
          )}
          {tab === 'terms' && (
            <div className="form-grid">
              <Field label="Mã điều khoản"><input value={modal.code} onChange={e => setModal({ ...modal, code: e.target.value })} /></Field>
              <Field label="Tên điều khoản"><input value={modal.name} onChange={e => setModal({ ...modal, name: e.target.value })} /></Field>
              <Field label="Số ngày thanh toán"><input type="number" value={modal.netDays} onChange={e => setModal({ ...modal, netDays: e.target.value })} /></Field>
              <Field label="Ân hạn (ngày)"><input type="number" value={modal.graceDays} onChange={e => setModal({ ...modal, graceDays: e.target.value })} /></Field>
              <Field label="Phạt chậm trả (%/năm)"><input type="number" step="0.5" value={modal.latePenaltyAnnualPct} onChange={e => setModal({ ...modal, latePenaltyAnnualPct: e.target.value })} /></Field>
            </div>
          )}
          {tab === 'reasons' && (
            <div className="form-grid">
              <Field label="Mã lý do"><input value={modal.code} onChange={e => setModal({ ...modal, code: e.target.value })} /></Field>
              <Field label="Diễn giải"><input value={modal.name} onChange={e => setModal({ ...modal, name: e.target.value })} /></Field>
              <Field label="Nhóm"><select value={modal.category} onChange={e => setModal({ ...modal, category: e.target.value })}><option value="Fee">Fee</option><option value="Dispute">Dispute</option><option value="Tax">Tax</option><option value="WriteOff">WriteOff</option></select></Field>
              <Field label="TK mặc định"><input value={modal.defaultGlAccount} onChange={e => setModal({ ...modal, defaultGlAccount: e.target.value })} /></Field>
              <Field label="Ngưỡng duyệt (VND)"><input type="number" value={modal.approvalThresholdAmount} onChange={e => setModal({ ...modal, approvalThresholdAmount: e.target.value })} /></Field>
              <Field label="SLA xử lý (giờ)"><input type="number" value={modal.slaHours} onChange={e => setModal({ ...modal, slaHours: e.target.value })} /></Field>
            </div>
          )}
        </Modal>
      )}
    </>
  )
}
