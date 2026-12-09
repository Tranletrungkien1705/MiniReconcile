import React, { useEffect, useMemo, useState } from 'react'
import { api, DISPUTE_STATUSES, fmtDate, fmtDateTime, fmtMoney } from '../api'
import { Badge, Drawer, Field, Flash, Icon, Modal, Pager } from '../components/Ui'
import { StatementImporterModal } from './Wave23EnterprisePages'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'

function paginateSlice(arr, page, pageSize) {
  const totalCount = arr.length
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))
  const safePage = Math.min(Math.max(1, page), totalPages)
  const items = arr.slice((safePage - 1) * pageSize, safePage * pageSize)
  return { items, page: safePage, pageSize, totalCount, totalPages }
}

export function ThreeWayPage({ refreshKey }) {
  const [wb, setWb] = useState(null)
  const [partners, setPartners] = useState([])
  const [selectedRuleId, setSelectedRuleId] = useState('')
  const [statusFilter, setStatusFilter] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [runResult, setRunResult] = useState(null)
  const [running, setRunning] = useState(false)
  const [msg, setMsg] = useState(null)
  const [bankModal, setBankModal] = useState(null)
  const [platModal, setPlatModal] = useState(null)
  const [showImport, setShowImport] = useState(false)
  const [pick, setPick] = useState({ bankId: null, platId: null, ledgerId: null })

  const load = async () => {
    try {
      const [r1, r2] = await Promise.all([api.threeWay(), api.partners()])
      setWb(r1.data)
      setPartners(r2.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  useEffect(() => { load() }, [refreshKey])

  const runAutoMatch = async () => {
    setRunning(true)
    try {
      const r = await api.smartRunThreeWay(selectedRuleId ? Number(selectedRuleId) : null)
      setRunResult(r.data)
      setMsg({
        ok: true,
        text: `Đã chạy đối soát 3 chiều: Khớp chính xác ${r.data.matchedExact}, Khớp kèm dung sai ${r.data.matchedWithTolerance}, Phát hiện lệch ${r.data.disputedCount} (Tạo ${r.data.ticketsCreated} phiếu tranh chấp).`
      })
      await load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
    finally { setRunning(false) }
  }

  const doManualMatch = async () => {
    try {
      const r = await api.manualMatch({
        bankLineId: pick.bankId,
        platformLineId: pick.platId,
        ledgerEntryId: pick.ledgerId,
        note: 'Khớp thủ công tại Bàn làm việc 3 Chiều'
      })
      setMsg({ ok: true, text: r.data.msg })
      setPick({ bankId: null, platId: null, ledgerId: null })
      await load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const unmatch = async (groupCode) => {
    try {
      const r = await api.unmatchGroup(groupCode)
      setMsg({ ok: true, text: r.data.msg })
      await load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const filterRow = (textFields, st) => {
    if (statusFilter !== '' && String(st) !== statusFilter) return false
    const k = q.trim().toLowerCase()
    if (!k) return true
    return textFields.some(f => String(f || '').toLowerCase().includes(k))
  }

  const bankFiltered = useMemo(() => (wb?.bankLines || []).filter(b => filterRow([b.bankCode, b.bankRefNo, b.parsedDocNo, b.partnerName, b.description, b.matchedGroupCode], b.matchStatus)), [wb, statusFilter, q])
  const platFiltered = useMemo(() => (wb?.platformLines || []).filter(p => filterRow([p.platformCode, p.orderCode, p.trackingNo, p.bankRefNo, p.partnerName, p.matchedGroupCode], p.matchStatus)), [wb, statusFilter, q])
  const ledgerFiltered = useMemo(() => (wb?.ledgerLines || []).filter(l => filterRow([l.docNo, l.partnerCode, l.partnerName, l.channelCode, l.note, l.matchGroupCode], l.matchStatus)), [wb, statusFilter, q])

  const bankPaged = paginateSlice(bankFiltered, page, pageSize)
  const platPaged = paginateSlice(platFiltered, page, pageSize)
  const ledgerPaged = paginateSlice(ledgerFiltered, page, pageSize)
  const maxTotal = Math.max(bankFiltered.length, platFiltered.length, ledgerFiltered.length)
  const maxPages = Math.max(1, Math.ceil(maxTotal / pageSize))

  const threeWayExport = useMemo(() => {
    const combinedRows = [
      ...bankFiltered.map(b => ['Ngân hàng 112', b.bankCode, b.bankRefNo, fmtDate(b.transactionDate), b.amount || 0, b.varianceAmount || 0, b.matchStatusText, b.matchedGroupCode || '—', b.parsedDocNo || b.description || '']),
      ...platFiltered.map(p => [p.sourceType || 'Sàn/COD', p.platformCode, p.orderCode, fmtDate(p.settlementDate), p.netPayoutAmount || 0, p.varianceAmount || 0, p.matchStatusText, p.matchedGroupCode || '—', p.discrepancyReason || '']),
      ...ledgerFiltered.map(l => ['Sổ cái 131/331', l.channelCode || 'ERP', l.docNo, fmtDate(l.entryDate), l.amount || 0, 0, l.matchStatusText, l.matchGroupCode || '—', l.partnerName || l.partnerCode || ''])
    ]
    return {
      title: 'Đối soát Tự động 3 Chiều (Bank 112 · Sàn/COD · Sổ cái)',
      fileNameBase: 'MiniReconcile-DoiSoat3Chieu',
      onExportExcel: () => api.exportTableExcel({
        title: 'Đối soát 3 Chiều',
        fileName: 'MiniReconcile-DoiSoat3Chieu.xlsx',
        headers: ['Nguồn', 'Kênh / NH', 'Mã CT / Đơn', 'Ngày', 'Giá trị (VND)', 'Chênh lệch', 'Trạng thái', 'Nhóm khớp', 'Diễn giải'],
        rows: combinedRows
      }),
      onExportPdf: () => api.exportTablePdf({
        title: 'BẢNG KÊ ĐỐI SOÁT 3 CHIỀU (BANK 112 ↔ SÀN/COD ↔ SỔ CÁI)',
        fileName: 'MiniReconcile-DoiSoat3Chieu.pdf',
        headers: ['Nguồn', 'Kênh', 'Mã CT', 'Ngày', 'Giá trị', 'Trạng thái', 'Nhóm khớp'],
        rows: combinedRows.map(r => [r[0], r[1], r[2], r[3], fmtMoney(r[4]), r[6], r[7]])
      })
    }
  }, [bankFiltered, platFiltered, ledgerFiltered])
  useVinaPageExport(threeWayExport, [threeWayExport])

  if (!wb) return <div className="card"><p className="muted">Đang tải bàn làm việc đối soát 3 chiều...</p></div>
  const sum = wb.summary

  return (
    <>
      <Flash msg={msg} />
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tỷ lệ khớp 3 chiều</span><span className="kpi-icon"><Icon name="threeway" size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{sum.matchRatePct}%</div>
          <div className="kpi-sub"><span>Tổng lệch: {fmtMoney(sum.totalVariance)}</span><span className="delta-up">3-Way Auto</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Sao kê Ngân hàng 112</span><span className="kpi-icon"><Icon name="doc" size={16} /></span></div>
          <div className="kpi-val">{sum.bankMatched} / {sum.bankTotal}</div>
          <div className="kpi-sub"><span>Chưa khớp: {sum.bankUnmatched} dòng</span><span className="badge primary">Bank 112</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Sàn TMĐT &amp; COD</span><span className="kpi-icon"><Icon name="bar" size={16} /></span></div>
          <div className="kpi-val">{sum.platformMatched} / {sum.platformTotal}</div>
          <div className="kpi-sub"><span>Chưa khớp: {sum.platformUnmatched} dòng</span><span className="badge info">Shopee/TikTok/COD</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Ngoại lệ / Tranh chấp</span><span className="kpi-icon"><Icon name="dispute" size={16} /></span></div>
          <div className="kpi-val" style={{ color: sum.disputedLines > 0 ? 'var(--err)' : 'var(--ok)' }}>{sum.disputedLines}</div>
          <div className="kpi-sub"><span>Vượt dung sai tự mở Ticket</span><span className="badge danger">Exception</span></div>
        </div>
      </div>

      {runResult && (
        <div className="card" style={{ background: 'var(--brand-soft)', borderColor: 'var(--brand-border)' }}>
          <div className="row" style={{ justifyContent: 'space-between' }}>
            <div>
              <strong>Kết quả phiên Đối soát Tự động 3 Chiều vừa chạy:</strong>{' '}
              Khớp 0đ: <Badge text={`${runResult.matchedExact} nhóm`} css="success" />{' '}
              Khớp trong dung sai: <Badge text={`${runResult.matchedWithTolerance} nhóm`} css="info" />{' '}
              Phát hiện lệch vượt ngưỡng: <Badge text={`${runResult.disputedCount} vụ · ${runResult.ticketsCreated} Ticket mới`} css="danger" />
            </div>
            <div className="tnum" style={{ fontWeight: 700 }}>Giá trị đã khớp: {fmtMoney(runResult.totalMatchedValue)}</div>
          </div>
        </div>
      )}

      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Bàn làm việc Đối soát Tự động 3 Chiều (Bank 112 ↔ Sàn/COD ↔ Sổ cái ERP)</h1>
            <div className="muted">Tick chọn từng nguồn để khớp thủ công hoặc bấm Chạy Đối Soát Tự Động 3 Chiều theo bộ quy tắc dung sai</div>
          </div>
          <div className="row">
            <button type="button" className="btn ghost sm" onClick={() => setShowImport(true)}><Icon name="plus" size={14} /> Import Sao kê CSV</button>
            <button type="button" className="btn ghost sm" onClick={() => setBankModal({ bankCode: 'VCB', accountNumber: '0011008899123', bankRefNo: '', parsedDocNo: '', description: '', amount: '', transactionDate: new Date().toISOString().slice(0, 10), partnerId: '' })}><Icon name="plus" size={14} /> Thêm Sao kê NH</button>
            <button type="button" className="btn ghost sm" onClick={() => setPlatModal({ sourceType: 'Marketplace', platformCode: 'SHOPEE', orderCode: '', trackingNo: '', grossAmount: '', platformFee: 0, taxWithheld: 0, netPayoutAmount: '', bankRefNo: '', settlementDate: new Date().toISOString().slice(0, 10), partnerId: '' })}><Icon name="plus" size={14} /> Thêm Sàn/COD</button>
            <button type="button" className="btn sm" disabled={running} onClick={runAutoMatch}>
              <Icon name="zap" size={14} /> {running ? 'Đang đối soát...' : 'Smart Auto-Match 3 Chiều'}
            </button>
          </div>
        </div>

        <div className="flash ok" style={{ marginBottom: 12, background: '#f8fafc', borderColor: '#c7d2fe', color: '#1e1b4b' }}>
          <span>
            <strong>Nguyên tắc Khớp 3 Chiều:</strong> (1) Tiền về Sao kê Ngân hàng <strong>112</strong> ↔ (2) Net Payout từ <strong>Sàn TMĐT / NVC COD</strong> (GMV − Phí sàn − Thuế) ↔ (3) Công nợ ghi nhận trên <strong>Sổ cái 131/331</strong>. Sai lệch ≤ Ngưỡng dung sai tự hạch toán phí 6425; vượt ngưỡng tự mở Ticket Tranh chấp.
          </span>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ maxWidth: 260 }}>
            <label>Quy tắc dung sai áp dụng</label>
            <select value={selectedRuleId} onChange={e => setSelectedRuleId(e.target.value)}>
              <option value="">Tự động theo kênh (Ưu tiên #1–#3)</option>
              {(wb.rules || []).map(r => <option key={r.id} value={r.id}>{r.code} — {r.name} (±{fmtMoney(r.maxAmountToleranceVnd)} / {r.maxPctTolerance}%)</option>)}
            </select>
          </div>
          <div className="f-item" style={{ maxWidth: 180 }}>
            <label>Trạng thái khớp</label>
            <select value={statusFilter} onChange={e => { setStatusFilter(e.target.value); setPage(1) }}>
              <option value="">— Tất cả —</option>
              <option value="0">Chưa khớp</option>
              <option value="1">Khớp tự động</option>
              <option value="2">Khớp kèm dung sai</option>
              <option value="3">Khớp thủ công</option>
              <option value="4">Lệch / Tranh chấp</option>
            </select>
          </div>
          <div className="f-item">
            <label>Tìm mã tham chiếu, đơn hàng, chứng từ, nhóm</label>
            <input placeholder="VD: TT-PAY, GHN, SP-PAY, 3W-..." value={q} onChange={e => { setQ(e.target.value); setPage(1) }} />
          </div>
          {(pick.bankId || pick.platId || pick.ledgerId) && (
            <button type="button" className="btn success sm" onClick={doManualMatch}>
              Khớp thủ công ({[pick.bankId && 'NH', pick.platId && 'Sàn/COD', pick.ledgerId && 'Sổ cái'].filter(Boolean).join(' + ')})
            </button>
          )}
        </div>

        <div className="workbench-grid">
          {/* Source 1: Bank Statement 112 */}
          <div className="card" style={{ marginBottom: 0, padding: 12 }}>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
              <strong style={{ color: 'var(--brand)' }}>1. Sao kê Ngân hàng 112 ({bankFiltered.length})</strong>
              <span className="pill">Inflow / Outflow</span>
            </div>
            <div className="table-wrap">
              <table>
                <thead><tr><th></th><th>NH / Mã GD</th><th className="right">Số tiền</th><th>Trạng thái</th><th></th></tr></thead>
                <tbody>
                  {bankPaged.items.map(b => (
                    <tr key={b.id}>
                      <td><input type="checkbox" aria-label={`Chọn sao kê ${b.bankRefNo}`} checked={pick.bankId === b.id} onChange={() => setPick(s => ({ ...s, bankId: s.bankId === b.id ? null : b.id }))} /></td>
                      <td>
                        <div className="mono" style={{ fontWeight: 700 }}>{b.bankCode} · {b.bankRefNo}</div>
                        <div className="muted cell-ellipsis" style={{ maxWidth: 165 }}>{b.parsedDocNo || b.description}</div>
                        {b.matchedGroupCode && <div className="mono" style={{ fontSize: 10.5, color: 'var(--brand)' }}>{b.matchedGroupCode} <button type="button" className="btn gray xs" style={{ padding: '0 4px', minHeight: 16 }} onClick={() => unmatch(b.matchedGroupCode)}>Hủy</button></div>}
                      </td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>
                        {fmtMoney(b.amount)}
                        {b.varianceAmount > 0 && <div style={{ fontSize: 10.5, color: 'var(--warn)' }}>Δ {fmtMoney(b.varianceAmount)}</div>}
                      </td>
                      <td><Badge text={b.matchStatusText} css={b.matchStatusCss} /></td>
                      <td className="right">
                        <div className="row" style={{ gap: 3, justifyContent: 'flex-end' }}>
                          <button type="button" className="btn gray xs" title="Sửa" onClick={() => setBankModal({ ...b, transactionDate: String(b.transactionDate).slice(0, 10) })}><Icon name="edit" size={11} /></button>
                          <button type="button" className="btn gray xs" title="Xóa" onClick={async () => { if (!confirm(`Xóa ${b.bankRefNo}?`)) return; await api.deleteBankLine(b.id); load() }}><Icon name="trash" size={11} /></button>
                        </div>
                      </td>
                    </tr>
                  ))}
                  {bankPaged.items.length === 0 && <tr><td colSpan={5} className="muted center" style={{ padding: 16 }}>Không có dòng sao kê.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>

          {/* Source 2: Platform / COD */}
          <div className="card" style={{ marginBottom: 0, padding: 12 }}>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
              <strong style={{ color: 'var(--info)' }}>2. Sàn TMĐT &amp; COD ({platFiltered.length})</strong>
              <span className="pill">Net Payout</span>
            </div>
            <div className="table-wrap">
              <table>
                <thead><tr><th></th><th>Sàn / Đơn</th><th className="right">Net về</th><th>Trạng thái</th><th></th></tr></thead>
                <tbody>
                  {platPaged.items.map(p => (
                    <tr key={p.id}>
                      <td><input type="checkbox" aria-label={`Chọn chứng từ sàn ${p.orderCode}`} checked={pick.platId === p.id} onChange={() => setPick(s => ({ ...s, platId: s.platId === p.id ? null : p.id }))} /></td>
                      <td>
                        <div className="mono" style={{ fontWeight: 700 }}>{p.platformCode} · {p.orderCode}</div>
                        <div className="muted cell-ellipsis" style={{ maxWidth: 165 }}>{p.discrepancyReason || `Phí ${fmtMoney(p.platformFee)} · Thuế ${fmtMoney(p.taxWithheld)}`}</div>
                        {p.matchedGroupCode && <div className="mono" style={{ fontSize: 10.5, color: 'var(--brand)' }}>{p.matchedGroupCode}</div>}
                      </td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>
                        {fmtMoney(p.netPayoutAmount)}
                        {p.varianceAmount > 0 && <div style={{ fontSize: 10.5, color: 'var(--err)' }}>Δ {fmtMoney(p.varianceAmount)}</div>}
                      </td>
                      <td><Badge text={p.matchStatusText} css={p.matchStatusCss} /></td>
                      <td className="right">
                        <div className="row" style={{ gap: 3, justifyContent: 'flex-end' }}>
                          <button type="button" className="btn gray xs" title="Sửa" onClick={() => setPlatModal({ ...p, settlementDate: String(p.settlementDate).slice(0, 10) })}><Icon name="edit" size={11} /></button>
                          <button type="button" className="btn gray xs" title="Xóa" onClick={async () => { if (!confirm(`Xóa ${p.orderCode}?`)) return; await api.deletePlatformLine(p.id); load() }}><Icon name="trash" size={11} /></button>
                        </div>
                      </td>
                    </tr>
                  ))}
                  {platPaged.items.length === 0 && <tr><td colSpan={5} className="muted center" style={{ padding: 16 }}>Không có dòng Sàn/COD.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>

          {/* Source 3: Internal Ledger */}
          <div className="card" style={{ marginBottom: 0, padding: 12 }}>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
              <strong style={{ color: 'var(--ok)' }}>3. Sổ cái Công nợ ERP ({ledgerFiltered.length})</strong>
              <span className="pill">131 / 331</span>
            </div>
            <div className="table-wrap">
              <table>
                <thead><tr><th></th><th>Chứng từ / Đối tác</th><th className="right">Số tiền</th><th>Trạng thái</th></tr></thead>
                <tbody>
                  {ledgerPaged.items.map(l => (
                    <tr key={l.id}>
                      <td><input type="checkbox" aria-label={`Chọn bút toán ${l.docNo}`} checked={pick.ledgerId === l.id} onChange={() => setPick(s => ({ ...s, ledgerId: s.ledgerId === l.id ? null : l.id }))} /></td>
                      <td>
                        <div className="mono" style={{ fontWeight: 700 }}>{l.docNo} <span className="pill">{l.typeText}</span></div>
                        <div className="muted cell-ellipsis" style={{ maxWidth: 165 }}>{l.partnerName || l.partnerCode}</div>
                        {l.matchGroupCode && <div className="mono" style={{ fontSize: 10.5, color: 'var(--brand)' }}>{l.matchGroupCode}</div>}
                      </td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.amount)}</td>
                      <td><Badge text={l.matchStatusText} css={l.matchStatusCss} /></td>
                    </tr>
                  ))}
                  {ledgerPaged.items.length === 0 && <tr><td colSpan={4} className="muted center" style={{ padding: 16 }}>Không có bút toán.</td></tr>}
                </tbody>
              </table>
            </div>
          </div>
        </div>

        <Pager page={Math.min(page, maxPages)} pageSize={pageSize} totalCount={maxTotal} totalPages={maxPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {bankModal && (
        <Modal title={bankModal.id ? `Sửa dòng sao kê ${bankModal.bankRefNo}` : 'Thêm dòng sao kê Ngân hàng 112'} onClose={() => setBankModal(null)} footer={
          <>
            <button type="button" className="btn gray sm" onClick={() => setBankModal(null)}>Hủy</button>
            <button type="button" className="btn sm" onClick={async () => {
              try {
                const payload = { ...bankModal, partnerId: bankModal.partnerId ? Number(bankModal.partnerId) : null, amount: Number(bankModal.amount) }
                const r = bankModal.id ? await api.updateBankLine(bankModal.id, payload) : await api.createBankLine(payload)
                setMsg({ ok: true, text: r.data.msg }); setBankModal(null); load()
              } catch (e) { setMsg({ ok: false, text: e.message }) }
            }}>Lưu sao kê</button>
          </>
        }>
          <div className="form-grid">
            <Field label="Ngân hàng"><select value={bankModal.bankCode} onChange={e => setBankModal({ ...bankModal, bankCode: e.target.value })}><option value="VCB">VCB</option><option value="TCB">TCB</option><option value="ACB">ACB</option><option value="BIDV">BIDV</option><option value="MB">MB</option></select></Field>
            <Field label="Mã tham chiếu NH *"><input value={bankModal.bankRefNo} onChange={e => setBankModal({ ...bankModal, bankRefNo: e.target.value })} /></Field>
            <Field label="Số chứng từ đối ứng"><input placeholder="VD: TT-PAY-2602" value={bankModal.parsedDocNo || ''} onChange={e => setBankModal({ ...bankModal, parsedDocNo: e.target.value })} /></Field>
            <Field label="Số tiền (VND) *"><input type="number" value={bankModal.amount} onChange={e => setBankModal({ ...bankModal, amount: e.target.value })} /></Field>
            <Field label="Ngày giao dịch"><input type="date" value={bankModal.transactionDate} onChange={e => setBankModal({ ...bankModal, transactionDate: e.target.value })} /></Field>
            <Field label="Đối tác"><select value={bankModal.partnerId || ''} onChange={e => setBankModal({ ...bankModal, partnerId: e.target.value })}><option value="">— Chưa định danh —</option>{partners.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}</select></Field>
            <div style={{ gridColumn: '1 / -1' }}><Field label="Nội dung chuyển khoản"><input value={bankModal.description} onChange={e => setBankModal({ ...bankModal, description: e.target.value })} /></Field></div>
          </div>
        </Modal>
      )}

      {platModal && (
        <Modal title={platModal.id ? `Sửa quyết toán ${platModal.orderCode}` : 'Thêm chứng từ Sàn TMĐT / COD'} onClose={() => setPlatModal(null)} footer={
          <>
            <button type="button" className="btn gray sm" onClick={() => setPlatModal(null)}>Hủy</button>
            <button type="button" className="btn sm" onClick={async () => {
              try {
                const payload = {
                  ...platModal,
                  partnerId: platModal.partnerId ? Number(platModal.partnerId) : null,
                  grossAmount: Number(platModal.grossAmount) || 0,
                  platformFee: Number(platModal.platformFee) || 0,
                  taxWithheld: Number(platModal.taxWithheld) || 0,
                  netPayoutAmount: Number(platModal.netPayoutAmount) || 0
                }
                const r = platModal.id ? await api.updatePlatformLine(platModal.id, payload) : await api.createPlatformLine(payload)
                setMsg({ ok: true, text: r.data.msg }); setPlatModal(null); load()
              } catch (e) { setMsg({ ok: false, text: e.message }) }
            }}>Lưu chứng từ</button>
          </>
        }>
          <div className="form-grid">
            <Field label="Loại nguồn"><select value={platModal.sourceType} onChange={e => setPlatModal({ ...platModal, sourceType: e.target.value })}><option value="Marketplace">Marketplace (Sàn TMĐT)</option><option value="COD">COD (Đơn vị vận chuyển)</option></select></Field>
            <Field label="Kênh / NVC"><select value={platModal.platformCode} onChange={e => setPlatModal({ ...platModal, platformCode: e.target.value })}><option value="SHOPEE">SHOPEE</option><option value="TIKTOK">TIKTOK</option><option value="GHTK">GHTK</option><option value="GHN">GHN</option><option value="VNPAY">VNPAY</option></select></Field>
            <Field label="Mã đơn / Phiên QT *"><input value={platModal.orderCode} onChange={e => setPlatModal({ ...platModal, orderCode: e.target.value })} /></Field>
            <Field label="Mã tham chiếu NH"><input value={platModal.bankRefNo || ''} onChange={e => setPlatModal({ ...platModal, bankRefNo: e.target.value })} /></Field>
            <Field label="Doanh thu gộp (GMV)"><input type="number" value={platModal.grossAmount} onChange={e => setPlatModal({ ...platModal, grossAmount: e.target.value })} /></Field>
            <Field label="Phí sàn / Phí COD"><input type="number" value={platModal.platformFee} onChange={e => setPlatModal({ ...platModal, platformFee: e.target.value })} /></Field>
            <Field label="Thuế khấu trừ NĐ117"><input type="number" value={platModal.taxWithheld} onChange={e => setPlatModal({ ...platModal, taxWithheld: e.target.value })} /></Field>
            <Field label="Tiền thực về (Net) *"><input type="number" value={platModal.netPayoutAmount} onChange={e => setPlatModal({ ...platModal, netPayoutAmount: e.target.value })} /></Field>
            <Field label="Ngày quyết toán"><input type="date" value={platModal.settlementDate} onChange={e => setPlatModal({ ...platModal, settlementDate: e.target.value })} /></Field>
            <Field label="Đối tác"><select value={platModal.partnerId || ''} onChange={e => setPlatModal({ ...platModal, partnerId: e.target.value })}><option value="">— Chọn đối tác —</option>{partners.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}</select></Field>
          </div>
        </Modal>
      )}
      {showImport && <StatementImporterModal onClose={() => setShowImport(false)} onImported={res => { setMsg({ ok: true, text: `Đã import ${res.importedCount} dòng (${res.batch?.batchNo})` }); load() }} />}
    </>
  )
}

export function DisputesPage({ refreshKey }) {
  const [rows, setRows] = useState([])
  const [partners, setPartners] = useState([])
  const [status, setStatus] = useState('')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [drawer, setDrawer] = useState(null)
  const [modal, setModal] = useState(null)
  const [note, setNote] = useState('')
  const [glCode, setGlCode] = useState('6425')
  const [woAmount, setWoAmount] = useState('')
  const [makerId, setMakerId] = useState('recon_maker')
  const [checkerId, setCheckerId] = useState('chief_acc')
  const [comment, setComment] = useState('')
  const [msg, setMsg] = useState(null)

  const load = async () => {
    try {
      const [r1, r2] = await Promise.all([api.disputes({ status: status === '' ? '' : status, q }), api.partners()])
      setRows(r1.data)
      setPartners(r2.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  useEffect(() => { load() }, [status, refreshKey])

  const openTicket = async (id) => {
    const r = await api.dispute(id)
    setDrawer(r.data)
    setNote(r.data.resolutionNote || '')
    setGlCode(r.data.proposedWriteOffGl || r.data.writeOffGlCode || '6425')
    setWoAmount(String(r.data.proposedAmount || r.data.discrepancyAmount || ''))
  }

  const proposeWo = async () => {
    try {
      const r = await api.proposeWriteOff(drawer.id, { glCode, amount: Number(woAmount) || drawer.discrepancyAmount, note, makerId })
      setMsg({ ok: true, text: r.data.msg })
      setDrawer(r.data.ticket)
      await load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const approveWo = async () => {
    try {
      const r = await api.approveWriteOff(drawer.id, { checkerId, note })
      setMsg({ ok: true, text: r.data.msg })
      setDrawer(r.data.ticket)
      await load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const rejectWo = async () => {
    try {
      const r = await api.rejectWriteOff(drawer.id, { checkerId, note: note || 'Yêu cầu bổ sung chứng từ' })
      setMsg({ ok: true, text: r.data.msg })
      setDrawer(r.data.ticket)
      await load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const transition = async (toStatus) => {
    try {
      const r = await api.transitionDispute(drawer.id, { status: toStatus, note, writeOffGlCode: toStatus === 4 ? glCode : null, actor: 'Kế toán Đối soát' })
      setMsg({ ok: true, text: r.data.msg })
      setDrawer(r.data.ticket)
      await load()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const sendComment = async () => {
    if (!comment.trim()) return
    try {
      const r = await api.addDisputeComment(drawer.id, { note: comment, actor: 'Kế toán Đối soát' })
      setDrawer(r.data.ticket)
      setComment('')
      setMsg({ ok: true, text: r.data.msg })
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const filtered = rows.filter(r => !q.trim() || [r.ticketNo, r.title, r.partnerName, r.refDocNo, r.sourceChannel].some(x => String(x || '').toLowerCase().includes(q.trim().toLowerCase())))
  const paged = paginateSlice(filtered, page, pageSize)

  const disputesExport = useMemo(() => ({
    title: 'Quản lý Phiếu Chênh lệch & Tranh chấp',
    fileNameBase: 'MiniReconcile-Disputes',
    onExportExcel: () => api.exportTableExcel({
      title: 'Danh sách Phiếu Tranh chấp',
      fileName: 'MiniReconcile-Disputes.xlsx',
      headers: ['Mã Ticket', 'Tiêu đề', 'Kênh', 'Chứng từ', 'Đối tác', 'Chênh lệch (VND)', 'Trạng thái', 'GL Write-off'],
      rows: filtered.map(d => [d.ticketNo, d.title, d.sourceChannel, d.refDocNo || '', d.partnerName || '', d.discrepancyAmount, d.statusText, d.writeOffGlCode || ''])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: 'DANH SÁCH PHIẾU TRANH CHẤP & NGOẠI LỆ ĐỐI SOÁT',
      fileName: 'MiniReconcile-Disputes.pdf',
      headers: ['Mã Ticket', 'Tiêu đề', 'Kênh', 'Chứng từ', 'Chênh lệch', 'Trạng thái'],
      rows: filtered.map(d => [d.ticketNo, d.title, d.sourceChannel, d.refDocNo || '—', fmtMoney(d.discrepancyAmount), d.statusText])
    })
  }), [filtered])
  useVinaPageExport(disputesExport, [disputesExport])

  const parsedLogs = useMemo(() => {
    try { return JSON.parse(drawer?.activityLogJson || '[]') } catch { return [] }
  }, [drawer])

  const steps = ['Unmatched', 'Investigating', 'Disputed', drawer?.status === 4 ? 'WriteOff' : 'Resolved']
  const stepIdx = drawer ? (drawer.status === 4 ? 3 : drawer.status) : 0

  return (
    <>
      <Flash msg={msg} />
      <div className="stage-grid">
        {DISPUTE_STATUSES.map(st => {
          const count = rows.filter(r => r.status === st.value).length
          const sumVal = rows.filter(r => r.status === st.value).reduce((a, b) => a + (b.discrepancyAmount || 0), 0)
          return (
            <button key={st.value} type="button"
              className={`stage-pill-card ${status === String(st.value) ? 'active' : ''}`}
              onClick={() => { setStatus(status === String(st.value) ? '' : String(st.value)); setPage(1) }}>
              <div className="row" style={{ justifyContent: 'space-between' }}>
                <Badge text={st.short} css={st.css} />
                <strong className="tnum">{count}</strong>
              </div>
              <div style={{ fontSize: 13, fontWeight: 700, marginTop: 4 }}>{st.label}</div>
              <div className="muted tnum">{fmtMoney(sumVal)}</div>
            </button>
          )
        })}
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Quản lý Phiếu Chênh lệch &amp; Tranh chấp (Dispute Workflow)</h1>
            <div className="muted">Chu trình chuẩn: Unmatched → Investigating → Disputed → Resolved / WriteOff (kèm tài khoản kế toán &amp; SLA 48h)</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm" onClick={() => setModal({ title: '', sourceChannel: 'Shopee', refDocNo: '', discrepancyAmount: '', reasonCode: 'FEE_DIFF', partnerId: '', assignedTo: 'Nguyễn Lan Anh', resolutionNote: '' })}><Icon name="plus" size={14} /> Tạo phiếu tranh chấp</button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ maxWidth: 320 }}>
            <label>Tìm theo mã ticket, tiêu đề, chứng từ, đối tác</label>
            <input value={q} onChange={e => { setQ(e.target.value); setPage(1) }} placeholder="VD: DSP-, SP-PAY, GHTK..." />
          </div>
          <div className="f-item" style={{ maxWidth: 200 }}>
            <label>Trạng thái</label>
            <select value={status} onChange={e => { setStatus(e.target.value); setPage(1) }}>
              <option value="">— Tất cả —</option>
              {DISPUTE_STATUSES.map(s => <option key={s.value} value={s.value}>{s.label}</option>)}
            </select>
          </div>
          <button type="button" className="btn ghost sm" onClick={load}><Icon name="search" size={14} /> Làm mới</button>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr><th>Mã Ticket</th><th>Tiêu đề &amp; Đối tác</th><th>Kênh / Lý do</th><th>Chứng từ</th><th className="right">Chênh lệch</th><th>SLA</th><th>Trạng thái</th><th className="right">Thao tác</th></tr>
            </thead>
            <tbody>
              {paged.items.map(d => (
                <tr key={d.id} className="clickable" onClick={() => openTicket(d.id)}>
                  <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{d.ticketNo}</td>
                  <td>
                    <div className="cell-ellipsis" style={{ fontWeight: 600, maxWidth: 260 }}>{d.title}</div>
                    <div className="muted">{d.partnerName || 'Chưa định danh'}</div>
                  </td>
                  <td><Badge text={d.sourceChannel} css="primary" /> <span className="pill">{d.reasonCode}</span></td>
                  <td className="mono">{d.refDocNo || '—'}</td>
                  <td className="right tnum" style={{ fontWeight: 700, color: 'var(--err)' }}>{fmtMoney(d.discrepancyAmount)}</td>
                  <td><Badge text={d.isSlaBreached ? 'Quá SLA' : fmtDate(d.slaDueAt)} css={d.isSlaBreached ? 'danger' : 'secondary'} /></td>
                  <td>
                    <Badge text={d.statusText} css={d.statusCss} />
                    {d.writeOffGlCode && <span className="pill mono" style={{ marginLeft: 4 }}>TK {d.writeOffGlCode}</span>}
                  </td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="row" style={{ justifyContent: 'flex-end', gap: 4 }}>
                      <button type="button" className="btn gray xs" title="Sửa" onClick={() => setModal({ ...d, partnerId: d.partnerId || '' })}><Icon name="edit" size={12} /></button>
                      <button type="button" className="btn gray xs" title="Xóa" onClick={async () => { if (!confirm(`Xóa phiếu ${d.ticketNo}?`)) return; await api.deleteDispute(d.id); load() }}><Icon name="trash" size={12} /></button>
                    </div>
                  </td>
                </tr>
              ))}
              {paged.items.length === 0 && <tr><td colSpan={8} className="muted center" style={{ padding: 24 }}>Không có phiếu tranh chấp nào.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pager page={paged.page} pageSize={pageSize} totalCount={paged.totalCount} totalPages={paged.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {drawer && (
        <Drawer
          title={`${drawer.ticketNo} — ${drawer.title}`}
          subtitle={`Kênh: ${drawer.sourceChannel} · Chứng từ: ${drawer.refDocNo || '—'} · SLA: ${fmtDateTime(drawer.slaDueAt)}`}
          badge={<Badge text={drawer.statusText} css={drawer.statusCss} />}
          onClose={() => setDrawer(null)}
          footer={
            <div className="row" style={{ width: '100%', justifyContent: 'space-between' }}>
              <div className="row">
                {drawer.status === 0 && (
                  <>
                    <button type="button" className="btn sm" onClick={() => transition(1)}>Tiếp nhận Điều tra (Investigating)</button>
                    <button type="button" className="btn warning sm" onClick={() => transition(2)}>Chuyển Khiếu nại (Disputed)</button>
                  </>
                )}
                {drawer.status === 1 && (
                  <>
                    <button type="button" className="btn warning sm" onClick={() => transition(2)}>Gửi Khiếu nại (Disputed)</button>
                    <button type="button" className="btn success sm" onClick={() => transition(3)}>Đóng Giải quyết (Resolved)</button>
                    <button type="button" className="btn gray sm" onClick={() => transition(4)}>Xóa lệch (Write-Off TK {glCode})</button>
                  </>
                )}
                {drawer.status === 2 && (
                  <>
                    <button type="button" className="btn ghost sm" onClick={() => transition(1)}>Trả về Điều tra</button>
                    <button type="button" className="btn success sm" onClick={() => transition(3)}>Xác nhận Đã thu hồi (Resolved)</button>
                    <button type="button" className="btn gray sm" onClick={() => transition(4)}>Xử lý Write-Off TK {glCode}</button>
                  </>
                )}
                {drawer.status === 3 && (
                  <button type="button" className="btn ghost sm" onClick={() => transition(1)}>Mở lại điều tra</button>
                )}
              </div>
              <button type="button" className="btn gray sm" onClick={() => setDrawer(null)}>Đóng</button>
            </div>
          }
        >
          <div className="stepper">
            {steps.map((lbl, idx) => (
              <div key={lbl} className={`step-node ${idx < stepIdx ? 'done' : ''} ${idx === stepIdx ? 'active' : ''}`}>
                <div className="step-dot">{idx < stepIdx ? '✓' : idx + 1}</div>
                <div className="step-label">{lbl}</div>
                {idx < steps.length - 1 && <div className="step-line" />}
              </div>
            ))}
          </div>

          <div className="dl">
            <div className="dl-item"><span className="k">Giá trị chênh lệch</span><span className="v tnum" style={{ color: 'var(--err)' }}>{fmtMoney(drawer.discrepancyAmount)}</span></div>
            <div className="dl-item"><span className="k">Mã lý do</span><span className="v mono">{drawer.reasonCode}</span></div>
            <div className="dl-item"><span className="k">Người phụ trách</span><span className="v">{drawer.assignedTo || 'Chưa phân công'}</span></div>
            <div className="dl-item"><span className="k">Kiểm soát Write-Off</span><span className="v mono">{drawer.approvalStatus || 'None'} · {drawer.writeOffGlCode || drawer.proposedWriteOffGl || '—'}</span></div>
          </div>

          <div className="card" style={{ background: 'var(--surface-subtle)' }}>
            <div className="form-grid">
              <Field label="Ghi chú giải quyết / Phương án xử lý">
                <input value={note} onChange={e => setNote(e.target.value)} placeholder="VD: Đã đối chiếu UNC, hạch toán phí ngân hàng..." />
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
                <div className="row" style={{ gap: 6 }}>
                  <input value={makerId} onChange={e => setMakerId(e.target.value)} placeholder="Maker ID" style={{ width: '50%' }} />
                  <input value={checkerId} onChange={e => setCheckerId(e.target.value)} placeholder="Checker ID" style={{ width: '50%' }} />
                </div>
              </Field>
            </div>
            {drawer.status !== 3 && drawer.status !== 4 && (
              <div className="row" style={{ marginTop: 10 }}>
                <button type="button" className="btn ghost sm" onClick={proposeWo}>1. Đề xuất Write-Off (Maker)</button>
                {drawer.approvalStatus === 'PendingChecker' && (
                  <>
                    <button type="button" className="btn success sm" onClick={approveWo}>2. Phê duyệt Write-Off (Checker ≠ {drawer.makerId})</button>
                    <button type="button" className="btn danger sm" onClick={rejectWo}>Từ chối</button>
                  </>
                )}
              </div>
            )}
          </div>

          <div className="section-h"><span>Nhật ký xử lý &amp; Trao đổi ({parsedLogs.length})</span></div>
          <div className="row" style={{ marginBottom: 12 }}>
            <input style={{ flex: 1 }} placeholder="Nhập cập nhật trao đổi với Sàn / NVC / Đại lý..." value={comment} onChange={e => setComment(e.target.value)} onKeyDown={e => e.key === 'Enter' && sendComment()} />
            <button type="button" className="btn ghost sm" onClick={sendComment}>Ghi nhật ký</button>
          </div>
          <div className="timeline">
            {parsedLogs.slice().reverse().map((lg, i) => (
              <div key={i} className="tl-item">
                <div className="tl-dot" />
                <div><strong>{lg.action}</strong> · <span className="muted">{lg.actor}</span> · <span className="muted tnum" style={{ fontSize: 11 }}>{fmtDateTime(lg.at)}</span></div>
                {lg.note && <div className="muted" style={{ marginTop: 2 }}>{lg.note}</div>}
              </div>
            ))}
          </div>
        </Drawer>
      )}

      {modal && (
        <Modal title={modal.id ? `Sửa phiếu ${modal.ticketNo}` : 'Tạo phiếu Tranh chấp / Ngoại lệ mới'} onClose={() => setModal(null)} footer={
          <>
            <button type="button" className="btn gray sm" onClick={() => setModal(null)}>Hủy</button>
            <button type="button" className="btn sm" onClick={async () => {
              try {
                const payload = { ...modal, partnerId: modal.partnerId ? Number(modal.partnerId) : null, discrepancyAmount: Number(modal.discrepancyAmount) || 0 }
                const r = modal.id ? await api.updateDispute(modal.id, payload) : await api.createDispute(payload)
                setMsg({ ok: true, text: r.data.msg }); setModal(null); load()
              } catch (e) { setMsg({ ok: false, text: e.message }) }
            }}>Lưu phiếu</button>
          </>
        }>
          <div className="form-grid">
            <div style={{ gridColumn: '1 / -1' }}><Field label="Tiêu đề tranh chấp *"><input value={modal.title} onChange={e => setModal({ ...modal, title: e.target.value })} /></Field></div>
            <Field label="Kênh nguồn"><select value={modal.sourceChannel} onChange={e => setModal({ ...modal, sourceChannel: e.target.value })}><option value="Shopee">Shopee</option><option value="TikTok">TikTok</option><option value="GHTK">GHTK</option><option value="GHN">GHN</option><option value="Bank">Bank 112</option><option value="Ledger">Sổ cái ERP</option></select></Field>
            <Field label="Mã lý do"><select value={modal.reasonCode} onChange={e => setModal({ ...modal, reasonCode: e.target.value })}><option value="FEE_DIFF">FEE_DIFF — Sai phí sàn/PiShip</option><option value="MISSING_COD">MISSING_COD — Thiếu tiền COD</option><option value="SHORT_PAY">SHORT_PAY — Thanh toán thiếu</option><option value="BANK_FEE">BANK_FEE — Phí chuyển khoản</option><option value="UNIDENTIFIED">UNIDENTIFIED — Tiền lạ 3388</option><option value="VAT_DIFF">VAT_DIFF — Chênh VAT</option></select></Field>
            <Field label="Số chứng từ / Mã đơn"><input value={modal.refDocNo || ''} onChange={e => setModal({ ...modal, refDocNo: e.target.value })} /></Field>
            <Field label="Giá trị chênh lệch (VND) *"><input type="number" value={modal.discrepancyAmount} onChange={e => setModal({ ...modal, discrepancyAmount: e.target.value })} /></Field>
            <Field label="Đối tác liên quan"><select value={modal.partnerId || ''} onChange={e => setModal({ ...modal, partnerId: e.target.value })}><option value="">— Chưa định danh —</option>{partners.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}</select></Field>
            <Field label="Nhân viên phụ trách"><input value={modal.assignedTo || ''} onChange={e => setModal({ ...modal, assignedTo: e.target.value })} /></Field>
          </div>
        </Modal>
      )}
      {showImport && <StatementImporterModal onClose={() => setShowImport(false)} onImported={res => { setMsg({ ok: true, text: `Đã import ${res.importedCount} dòng (${res.batch?.batchNo})` }); load() }} />}
    </>
  )
}
