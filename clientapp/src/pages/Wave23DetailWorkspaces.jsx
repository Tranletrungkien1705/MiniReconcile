import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { api, fmtDate, fmtDateTime, fmtMoney } from '../api'
import { AgingBars, Badge, Field, Flash, Icon, Pager } from '../components/Ui'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'

function paginateSlice(arr, page, pageSize) {
  const totalCount = arr.length
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))
  const safePage = Math.min(Math.max(1, page), totalPages)
  const items = arr.slice((safePage - 1) * pageSize, safePage * pageSize)
  return { items, page: safePage, pageSize, totalCount, totalPages }
}

// ============================================================================
// 1. IMPORT BATCH FULL-PAGE WORKSPACE (/imports/:id)
// ============================================================================
export function ImportBatchDetailPage({ onChanged }) {
  const { id } = useParams()
  const nav = useNavigate()
  const [detail, setDetail] = useState(null)
  const [loading, setLoading] = useState(true)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)
  const [busyMatch, setBusyMatch] = useState(false)
  const [tab, setTab] = useState('lines')
  const [q, setQ] = useState('')
  const [matchFilter, setMatchFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  const flash = useCallback((ok, text) => {
    setMsg({ ok, text })
    setTimeout(() => setMsg(cur => (cur?.text === text ? null : cur)), 5000)
  }, [])

  const load = useCallback(async () => {
    setLoading(true)
    setErr('')
    try {
      const r = await api.importBatch(id)
      setDetail(r.data)
    } catch (e) {
      setDetail(null)
      setErr(e?.message || 'Không tải được chi tiết lô nạp sao kê.')
    } finally {
      setLoading(false)
    }
  }, [id])

  useEffect(() => { load() }, [load])

  const batch = detail?.batch || null
  const stats = detail?.matchStats || null
  const isBank = detail?.lineKind === 'Bank'

  const rawLines = useMemo(() => {
    if (!detail) return []
    return isBank ? (detail.bankLines || []) : (detail.platformLines || [])
  }, [detail, isBank])

  const filteredLines = useMemo(() => {
    const k = q.trim().toLowerCase()
    return rawLines.filter(l => {
      if (matchFilter !== '' && String(l.matchStatus) !== matchFilter) return false
      if (!k) return true
      const fields = isBank
        ? [l.bankRefNo, l.parsedDocNo, l.partnerName, l.partnerCode, l.description, l.matchedGroupCode, l.accountNumber]
        : [l.orderCode, l.trackingNo, l.partnerName, l.bankRefNo, l.matchedGroupCode, l.discrepancyReason, l.platformCode]
      return fields.some(x => String(x || '').toLowerCase().includes(k))
    })
  }, [rawLines, q, matchFilter, isBank])

  const pagedLines = useMemo(() => paginateSlice(filteredLines, page, pageSize), [filteredLines, page, pageSize])

  const exportCfg = useMemo(() => {
    const code = batch?.batchNo || `IMP-${id}`
    const headers = isBank
      ? ['Ngày GD', 'Mã GD NH', 'Số TK', 'Đối tác', 'Chứng từ tách', 'Số tiền (VND)', 'Trạng thái khớp', 'Nhóm khớp', 'Diễn giải']
      : ['Ngày QT', 'Kênh', 'Mã đơn', 'Đối tác', 'GMV', 'Phí sàn/COD', 'Thuế NĐ117', 'Thực nhận Net', 'Chênh lệch', 'Trạng thái khớp']
    const rows = filteredLines.map(l => isBank
      ? [fmtDate(l.transactionDate), l.bankRefNo || '—', l.accountNumber || '—', l.partnerName || '—', l.parsedDocNo || '—', l.amount || 0, l.matchStatusText || '—', l.matchedGroupCode || '—', l.description || '']
      : [fmtDate(l.settlementDate), l.platformCode || '—', l.orderCode || '—', l.partnerName || '—', l.grossAmount || 0, l.platformFee || 0, l.taxWithheld || 0, l.netPayoutAmount || 0, l.varianceAmount || 0, l.matchStatusText || '—'])
    const pdfHeaders = isBank
      ? ['Ngày GD', 'Mã GD', 'Đối tác', 'Chứng từ', 'Số tiền', 'Trạng thái']
      : ['Ngày QT', 'Mã đơn', 'Đối tác', 'GMV', 'Thực nhận', 'Trạng thái']
    const pdfRows = filteredLines.map(l => isBank
      ? [fmtDate(l.transactionDate), l.bankRefNo || '—', l.partnerName || '—', l.parsedDocNo || '—', fmtMoney(l.amount), l.matchStatusText || '—']
      : [fmtDate(l.settlementDate), l.orderCode || '—', l.partnerName || '—', fmtMoney(l.grossAmount), fmtMoney(l.netPayoutAmount), l.matchStatusText || '—'])
    return {
      title: batch ? `Lô sao kê ${batch.batchNo}` : 'Chi tiết Lô Nạp Sao kê',
      fileNameBase: `MiniReconcile-ImportBatch-${code}`,
      onExportExcel: () => api.exportTableExcel({
        title: `Chi tiết Lô Nạp Sao kê ${code}`,
        fileName: `MiniReconcile-ImportBatch-${code}.xlsx`,
        headers,
        rows
      }),
      onExportPdf: () => api.exportTablePdf({
        title: `CHI TIẾT LÔ NẠP SAO KÊ ${code}`,
        fileName: `MiniReconcile-ImportBatch-${code}.pdf`,
        headers: pdfHeaders,
        rows: pdfRows
      })
    }
  }, [batch, id, isBank, filteredLines])
  useVinaPageExport(exportCfg, [exportCfg])

  const runThreeWayNow = async () => {
    setBusyMatch(true)
    try {
      const r = await api.smartRunThreeWay()
      const d = r.data || {}
      flash(true, `Đã chạy đối soát 3 chiều: khớp chính xác ${d.matchedExact ?? 0}, khớp trong dung sai ${d.matchedWithinTolerance ?? 0}, phát hiện lệch ${d.discrepanciesCreated ?? 0}.`)
      await load()
      onChanged?.()
    } catch (e) {
      flash(false, e?.message || 'Chạy đối soát 3 chiều thất bại.')
    } finally {
      setBusyMatch(false)
    }
  }

  if (err && !detail) {
    return (
      <div className="card" data-no-row-detail="true">
        <Flash msg={{ ok: false, text: err }} />
        <button type="button" className="btn ghost sm" onClick={() => nav('/imports')}>← Quay lại Lịch sử Nạp Sao kê</button>
      </div>
    )
  }

  if (loading && !detail) {
    return (
      <div className="card" data-no-row-detail="true">
        <p className="muted">Đang tải không gian chi tiết lô nạp sao kê...</p>
      </div>
    )
  }

  const audits = detail?.auditLogs || []
  const dupRatio = batch && batch.totalRows > 0 ? Math.round((batch.duplicateRows * 1000) / batch.totalRows) / 10 : 0
  const matchedPct = stats?.matchRatePct ?? 0

  return (
    <div data-no-row-detail="true">
      <Flash msg={msg} />

      <div className="card">
        <div className="card-header" style={{ alignItems: 'flex-start' }}>
          <div style={{ minWidth: 0, flex: '1 1 360px' }}>
            <div className="row" style={{ gap: 8, marginBottom: 6 }}>
              <button type="button" className="btn ghost xs" onClick={() => nav('/imports')}>← Lịch sử Nạp Sao kê</button>
              <Badge text={`${batch.sourceType} · ${batch.channelCode}`} css="primary" />
              <Badge text={detail.statusText} css={detail.statusCss} />
              <span className="pill">SHA-256 Verified</span>
            </div>
            <h1 className="card-title" style={{ fontSize: 19 }}>Lô nạp sao kê {batch.batchNo}</h1>
            <div className="muted" style={{ marginTop: 2, wordBreak: 'break-word' }}>
              Tệp nguồn: <strong>{batch.fileName}</strong> · Người nạp: <strong className="mono">{batch.importedBy}</strong> · Lúc {fmtDateTime(batch.importedAt)}
            </div>
          </div>
          <div className="row" style={{ gap: 6 }}>
            <button type="button" className="btn sm" disabled={busyMatch} onClick={runThreeWayNow}>
              <Icon name="zap" size={14} /> {busyMatch ? 'Đang chạy 3-Way...' : 'Chạy lại Đối soát 3 Chiều'}
            </button>
            <button type="button" className="btn ghost sm" onClick={() => nav('/three-way')}>
              <Icon name="threeway" size={14} /> Mở Bàn Đối soát 3 Chiều
            </button>
            <button type="button" className="btn ghost sm" onClick={() => exportCfg.onExportExcel().catch(e => flash(false, e.message))}>
              <Icon name="file" size={14} /> Xuất Excel (.xlsx)
            </button>
            <button type="button" className="btn ghost sm" onClick={() => exportCfg.onExportPdf().catch(e => flash(false, e.message))}>
              <Icon name="printer" size={14} /> In / Tải PDF
            </button>
          </div>
        </div>

        <div className="dl" style={{ marginBottom: 0 }}>
          <div className="dl-item"><span className="k">Mã lô Import</span><span className="v mono" style={{ color: 'var(--brand)', fontWeight: 700 }}>{batch.batchNo}</span></div>
          <div className="dl-item"><span className="k">Loại nguồn / Kênh</span><span className="v">{batch.sourceType} / {batch.channelCode}</span></div>
          <div className="dl-item"><span className="k">Dòng Tổng / Nạp / Trùng</span><span className="v tnum">{batch.totalRows} / <strong style={{ color: 'var(--ok)' }}>{batch.importedRows}</strong> / {batch.duplicateRows} ({dupRatio}%)</span></div>
          <div className="dl-item"><span className="k">Trạng thái kiểm tra</span><span className="v"><Badge text={detail.statusText} css={detail.statusCss} /></span></div>
          <div className="dl-item" style={{ gridColumn: 'span 2' }}>
            <span className="k">Chữ ký băm SHA-256 chống nạp trùng</span>
            <span className="v mono" style={{ fontSize: 11.5, wordBreak: 'break-all' }}>{batch.fileHashSha256 || '—'}</span>
          </div>
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tổng giá trị lô sao kê</span><span className="badge primary">Batch Total</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(batch.totalAmount)}</div>
          <div className="kpi-sub"><span>{batch.importedRows} dòng nạp mới · {batch.duplicateRows} bỏ trùng</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tỷ lệ khớp 3 chiều (STP)</span><span className="badge success">{matchedPct}%</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--ok)' }}>{stats?.matchedCount ?? 0} / {stats?.totalLines ?? 0} dòng</div>
          <div className="kpi-sub"><span>Giá trị đã khớp: {fmtMoney(stats?.matchedAmount)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Chưa khớp (Unmatched)</span><span className="badge info">Chờ xử lý</span></div>
          <div className="kpi-val tnum">{stats?.unmatchedCount ?? 0} dòng</div>
          <div className="kpi-sub"><span>Giá trị chờ khớp: {fmtMoney(stats?.unmatchedAmount)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Cảnh báo lệch / Rò rỉ</span><span className="badge warning">Variance</span></div>
          <div className="kpi-val tnum" style={{ color: (stats?.discrepancyCount ?? 0) > 0 ? 'var(--err)' : 'var(--ok)' }}>{stats?.discrepancyCount ?? 0} dòng</div>
          <div className="kpi-sub"><span>Tổng chênh lệch: {fmtMoney(stats?.totalVariance)}</span></div>
        </div>
      </div>

      {detail.linkedByChannelFallback && (
        <div className="flash ok" style={{ marginBottom: 14 }}>
          <span>Lô dữ liệu mẫu khởi tạo: hiển thị các dòng sao kê tương ứng của kênh <strong>{batch.sourceType} / {batch.channelCode}</strong> để phục vụ rà soát và chạy lại khớp lệnh 3 chiều.</span>
        </div>
      )}

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'lines' ? 'active' : ''}`} onClick={() => setTab('lines')}>
          1. {isBank ? 'Dòng sao kê Ngân hàng 112' : 'Dòng quyết toán Sàn / COD 3PL'} ({rawLines.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'stats' ? 'active' : ''}`} onClick={() => setTab('stats')}>
          2. Thống kê Khớp lệnh &amp; Rò rỉ
        </button>
        <button type="button" className={`tab-btn ${tab === 'audit' ? 'active' : ''}`} onClick={() => setTab('audit')}>
          3. Nhật ký Kiểm toán ({audits.length})
        </button>
      </div>

      {tab === 'lines' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">{isBank ? 'Chi tiết dòng sao kê Ngân hàng / Cổng thanh toán đã phân tách' : 'Chi tiết dòng quyết toán Sàn TMĐT / COD 3PL đã phân tách'}</h2>
              <div className="muted">Tổng {filteredLines.length} dòng phù hợp bộ lọc · Bấm vào tên đối tác để mở sổ cái công nợ</div>
            </div>
          </div>

          <div className="filter-bar">
            <div className="f-item" style={{ maxWidth: 320 }}>
              <label>Tìm mã GD, mã đơn, chứng từ, đối tác</label>
              <input value={q} onChange={e => { setQ(e.target.value); setPage(1) }} placeholder="VD: VCB, SP-, GHTK, HD-..." />
            </div>
            <div className="f-item" style={{ maxWidth: 220 }}>
              <label>Trạng thái đối soát</label>
              <select value={matchFilter} onChange={e => { setMatchFilter(e.target.value); setPage(1) }}>
                <option value="">— Tất cả —</option>
                <option value="0">Chưa khớp (Unmatched)</option>
                <option value="1">Khớp tự động (AutoMatched)</option>
                <option value="2">Khớp trong dung sai (Tolerance)</option>
                <option value="3">Khớp thủ công (ManualMatched)</option>
                <option value="4">Khiếu nại / Lệch (Disputed)</option>
              </select>
            </div>
          </div>

          <div className="table-wrap">
            {isBank ? (
              <table data-no-row-detail="true">
                <thead>
                  <tr>
                    <th>Ngày GD</th>
                    <th>Mã GD NH</th>
                    <th>Kênh / Số TK</th>
                    <th>Đối tác</th>
                    <th>Chứng từ tách</th>
                    <th className="right">Số tiền</th>
                    <th>Trạng thái khớp</th>
                    <th>Mã nhóm</th>
                    <th>Diễn giải</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedLines.items.map(l => (
                    <tr key={l.id} data-no-row-detail="true">
                      <td className="muted">{fmtDate(l.transactionDate)}</td>
                      <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{l.bankRefNo}</td>
                      <td className="mono">{l.bankCode}{l.accountNumber ? ` · ${l.accountNumber}` : ''}</td>
                      <td>
                        {l.partnerId ? (
                          <button type="button" className="btn ghost xs" onClick={() => nav(`/partners/${l.partnerId}`)}>
                            {l.partnerName || l.partnerCode || `#${l.partnerId}`}
                          </button>
                        ) : (
                          <span>{l.partnerName || '—'}</span>
                        )}
                      </td>
                      <td className="mono">{l.parsedDocNo || '—'}</td>
                      <td className="right tnum" style={{ fontWeight: 700, color: l.txDirection === 1 ? 'var(--err)' : 'var(--ok)' }}>{fmtMoney(l.amount)}</td>
                      <td><Badge text={l.matchStatusText} css={l.matchStatusCss} /></td>
                      <td className="mono muted">{l.matchedGroupCode || '—'}</td>
                      <td className="cell-ellipsis" title={l.description}>{l.description || '—'}</td>
                    </tr>
                  ))}
                  {pagedLines.items.length === 0 && (
                    <tr><td colSpan={9} className="muted center" style={{ padding: 24 }}>Không có dòng sao kê nào thuộc bộ lọc hiện tại.</td></tr>
                  )}
                </tbody>
              </table>
            ) : (
              <table data-no-row-detail="true">
                <thead>
                  <tr>
                    <th>Ngày ĐH / QT</th>
                    <th>Mã đơn / Vận đơn</th>
                    <th>Đối tác</th>
                    <th className="right">GMV</th>
                    <th className="right">Phí sàn / COD</th>
                    <th className="right">Thuế NĐ117</th>
                    <th className="right">Thực nhận Net</th>
                    <th className="right">Chênh lệch</th>
                    <th>Trạng thái &amp; Cảnh báo</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedLines.items.map(l => (
                    <tr key={l.id} data-no-row-detail="true">
                      <td className="muted">
                        <div>{fmtDate(l.orderDate)}</div>
                        <div style={{ fontSize: 11 }}>QT: {fmtDate(l.settlementDate)}</div>
                      </td>
                      <td>
                        <div className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{l.orderCode}</div>
                        <div className="mono muted" style={{ fontSize: 11 }}>{l.platformCode}{l.bankRefNo ? ` · ${l.bankRefNo}` : ''}</div>
                      </td>
                      <td>
                        {l.partnerId ? (
                          <button type="button" className="btn ghost xs" onClick={() => nav(`/partners/${l.partnerId}`)}>
                            {l.partnerName || `#${l.partnerId}`}
                          </button>
                        ) : (
                          <span>{l.partnerName || '—'}</span>
                        )}
                      </td>
                      <td className="right tnum">{fmtMoney(l.grossAmount)}</td>
                      <td className="right tnum" style={{ color: 'var(--warn)' }}>{fmtMoney(l.platformFee)}</td>
                      <td className="right tnum muted">{fmtMoney(l.taxWithheld)}</td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.netPayoutAmount)}</td>
                      <td className="right tnum" style={{ fontWeight: 700, color: l.varianceAmount !== 0 ? 'var(--err)' : 'var(--text-muted)' }}>{fmtMoney(l.varianceAmount)}</td>
                      <td>
                        <Badge text={l.matchStatusText} css={l.matchStatusCss} />
                        {l.matchedGroupCode && <span className="mono muted" style={{ marginLeft: 6, fontSize: 11 }}>{l.matchedGroupCode}</span>}
                        {l.discrepancyReason && <div style={{ color: 'var(--err)', fontSize: 11.5, marginTop: 3 }}>{l.discrepancyReason}</div>}
                      </td>
                    </tr>
                  ))}
                  {pagedLines.items.length === 0 && (
                    <tr><td colSpan={9} className="muted center" style={{ padding: 24 }}>Không có dòng quyết toán nào thuộc bộ lọc hiện tại.</td></tr>
                  )}
                </tbody>
              </table>
            )}
          </div>

          <Pager
            page={pagedLines.page}
            pageSize={pagedLines.pageSize}
            totalCount={pagedLines.totalCount}
            totalPages={pagedLines.totalPages}
            onPage={setPage}
            onPageSize={ps => { setPageSize(ps); setPage(1) }}
          />
        </div>
      )}

      {tab === 'stats' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Tổng hợp chất lượng nạp &amp; kết quả khớp lệnh 3 chiều</h2>
              <div className="muted">Đánh giá tỷ lệ khớp tự động (STP), tỷ lệ lọc trùng SHA-256 và tổng hợp phí / thuế / rò rỉ trong lô</div>
            </div>
            <button type="button" className="btn sm" disabled={busyMatch} onClick={runThreeWayNow}>
              <Icon name="zap" size={14} /> {busyMatch ? 'Đang chạy...' : 'Chạy Smart 3-Way Match'}
            </button>
          </div>

          <div className="dl">
            <div className="dl-item"><span className="k">Tổng dòng phân tích</span><span className="v tnum">{stats?.totalLines ?? 0} dòng</span></div>
            <div className="dl-item"><span className="k">Đã khớp (Auto + Manual)</span><span className="v tnum" style={{ color: 'var(--ok)' }}>{stats?.matchedCount ?? 0} dòng ({matchedPct}%)</span></div>
            <div className="dl-item"><span className="k">Chưa khớp</span><span className="v tnum" style={{ color: 'var(--info)' }}>{stats?.unmatchedCount ?? 0} dòng ({fmtMoney(stats?.unmatchedAmount)})</span></div>
            <div className="dl-item"><span className="k">Cảnh báo / Chênh lệch</span><span className="v tnum" style={{ color: 'var(--err)' }}>{stats?.discrepancyCount ?? 0} dòng ({fmtMoney(stats?.totalVariance)})</span></div>
            <div className="dl-item"><span className="k">Tổng GMV / Giá trị gộp</span><span className="v tnum">{fmtMoney(stats?.totalGross)}</span></div>
            <div className="dl-item"><span className="k">Tổng Phí sàn / COD</span><span className="v tnum" style={{ color: 'var(--warn)' }}>{fmtMoney(stats?.totalFee)}</span></div>
            <div className="dl-item"><span className="k">Thuế khấu trừ NĐ 117</span><span className="v tnum">{fmtMoney(stats?.totalTax)}</span></div>
            <div className="dl-item"><span className="k">Thực nhận Net (112)</span><span className="v tnum" style={{ color: 'var(--brand)', fontWeight: 800 }}>{fmtMoney(stats?.totalNet)}</span></div>
          </div>

          <div style={{ marginTop: 12 }}>
            <div className="row" style={{ justifyContent: 'space-between', marginBottom: 6 }}>
              <span style={{ fontWeight: 600 }}>Tiến độ đối soát lô {batch.batchNo}</span>
              <span className="tnum" style={{ fontWeight: 700, color: 'var(--brand)' }}>{matchedPct}% đã khớp</span>
            </div>
            <div style={{ height: 12, background: '#e2e8f0', borderRadius: 999, overflow: 'hidden', display: 'flex' }}>
              <div style={{ width: `${matchedPct}%`, background: 'var(--ok)', transition: 'width .25s' }} />
              {stats?.totalLines > 0 && stats.discrepancyCount > 0 && (
                <div style={{ width: `${Math.round((stats.discrepancyCount * 100) / stats.totalLines)}%`, background: 'var(--err)' }} />
              )}
            </div>
          </div>
        </div>
      )}

      {tab === 'audit' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Nhật ký Kiểm toán Lô nạp {batch.batchNo}</h2>
              <div className="muted">Dấu vết kiểm toán bất biến cho thao tác nạp tệp, lọc trùng SHA-256 và đối soát</div>
            </div>
          </div>
          <div className="table-wrap">
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Thời điểm</th>
                  <th>Thực thể</th>
                  <th>Mã chứng từ</th>
                  <th>Hành động</th>
                  <th>Người thực hiện</th>
                  <th>Chi tiết kiểm toán</th>
                </tr>
              </thead>
              <tbody>
                {audits.map(a => (
                  <tr key={a.id} data-no-row-detail="true">
                    <td className="muted">{fmtDateTime(a.createdAt)}</td>
                    <td className="mono">{a.entityName}</td>
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{a.recordId}</td>
                    <td><Badge text={a.action} css="info" /></td>
                    <td className="mono">{a.actor}</td>
                    <td>{a.details}</td>
                  </tr>
                ))}
                {audits.length === 0 && (
                  <tr><td colSpan={6} className="muted center" style={{ padding: 20 }}>Chưa có bản ghi kiểm toán riêng cho lô này.</td></tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  )
}

// ============================================================================
// 2. NETTING BATCH FULL-PAGE WORKSPACE (/ar/netting/:id)
// ============================================================================
export function NettingBatchDetailPage({ onChanged }) {
  const { id } = useParams()
  const nav = useNavigate()
  const [detail, setDetail] = useState(null)
  const [loading, setLoading] = useState(true)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)
  const [checkerId, setCheckerId] = useState('chief_acc')
  const [approving, setApproving] = useState(false)
  const [tab, setTab] = useState('offset')
  const [q, setQ] = useState('')
  const [dirFilter, setDirFilter] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  const flash = useCallback((ok, text) => {
    setMsg({ ok, text })
    setTimeout(() => setMsg(cur => (cur?.text === text ? null : cur)), 5000)
  }, [])

  const load = useCallback(async () => {
    setLoading(true)
    setErr('')
    try {
      const r = await api.nettingBatch(id)
      setDetail(r.data)
    } catch (e) {
      setDetail(null)
      setErr(e?.message || 'Không tải được chi tiết lô bù trừ công nợ.')
    } finally {
      setLoading(false)
    }
  }, [id])

  useEffect(() => { load() }, [load])

  const batch = detail?.batch || null
  const partner = detail?.partner || null

  const filteredLedger = useMemo(() => {
    const list = detail?.partnerLedger || []
    const k = q.trim().toLowerCase()
    return list.filter(e => {
      if (dirFilter !== '' && String(e.directionText) !== dirFilter) return false
      if (!k) return true
      return [e.docNo, e.typeText, e.channelCode, e.note, e.matchStatusText].some(x => String(x || '').toLowerCase().includes(k))
    })
  }, [detail, q, dirFilter])

  const pagedLedger = useMemo(() => paginateSlice(filteredLedger, page, pageSize), [filteredLedger, page, pageSize])

  const exportCfg = useMemo(() => {
    const code = batch?.batchNo || `NET-${id}`
    const impact = detail?.ledgerImpact || []
    return {
      title: batch ? `Bù trừ công nợ ${batch.batchNo}` : 'Chi tiết Bù trừ Công nợ 131 ↔ 331',
      fileNameBase: `MiniReconcile-Netting-${code}`,
      onExportExcel: () => api.exportTableExcel({
        title: `Biên bản Bù trừ Công nợ ${code} — ${batch?.partnerName || ''}`,
        fileName: `MiniReconcile-Netting-${code}.xlsx`,
        headers: ['Ngày CT', 'Số chứng từ', 'Tài khoản', 'Chiều', 'Nghiệp vụ', 'Số tiền (VND)', 'Trạng thái', 'Người duyệt', 'Diễn giải'],
        rows: impact.map(r => [fmtDate(r.entryDate), r.docNo, r.accountCode, r.directionText, r.typeText, r.amount || 0, r.statusText, r.approvedBy || '—', r.note || ''])
      }),
      onExportPdf: () => api.exportTablePdf({
        title: `BIÊN BẢN BÙ TRỪ CÔNG NỢ 131 ↔ 331 (${code})`,
        fileName: `MiniReconcile-Netting-${code}.pdf`,
        headers: ['Ngày CT', 'Số CT', 'Tài khoản', 'Số tiền', 'Trạng thái', 'Người duyệt'],
        rows: impact.map(r => [fmtDate(r.entryDate), r.docNo, r.accountCode, fmtMoney(r.amount), r.statusText, r.approvedBy || '—'])
      })
    }
  }, [batch, detail, id])
  useVinaPageExport(exportCfg, [exportCfg])

  const handleApprove = async () => {
    if (!batch) return
    const cid = checkerId.trim()
    if (!cid) {
      flash(false, 'Cần nhập định danh Người duyệt (Checker).')
      return
    }
    if (cid.toLowerCase() === String(batch.makerId || '').trim().toLowerCase()) {
      flash(false, `Vi phạm kiểm soát Maker ≠ Checker: Người duyệt '${cid}' không được trùng với Maker '${batch.makerId}'.`)
      return
    }
    setApproving(true)
    try {
      const r = await api.approveNettingBatch(batch.id, { checkerId: cid })
      flash(true, r.data?.msg || 'Đã phê duyệt lô cấn trừ và ghi sổ 131/331.')
      await load()
      onChanged?.()
    } catch (e) {
      flash(false, e?.message || 'Phê duyệt lô cấn trừ thất bại.')
    } finally {
      setApproving(false)
    }
  }

  if (err && !detail) {
    return (
      <div className="card" data-no-row-detail="true">
        <Flash msg={{ ok: false, text: err }} />
        <button type="button" className="btn ghost sm" onClick={() => nav('/ar/netting')}>← Quay lại Danh sách Bù trừ công nợ</button>
      </div>
    )
  }

  if (loading && !detail) {
    return (
      <div className="card" data-no-row-detail="true">
        <p className="muted">Đang tải không gian làm việc Bù trừ công nợ 131 ↔ 331...</p>
      </div>
    )
  }

  const isApproved = batch.status === 'Approved'
  const impactRows = detail.ledgerImpact || []
  const audits = detail.auditLogs || []
  const steps = ['1. Maker lập đề xuất', '2. Kiểm soát Maker ≠ Checker', '3. Phê duyệt & Ghi sổ 131/331']
  const curStepIdx = isApproved ? 2 : 1
  const sameActorConflict = checkerId.trim().toLowerCase() === String(batch.makerId || '').trim().toLowerCase()

  return (
    <div data-no-row-detail="true">
      <Flash msg={msg} />

      <div className="card">
        <div className="card-header" style={{ alignItems: 'flex-start' }}>
          <div style={{ minWidth: 0, flex: '1 1 360px' }}>
            <div className="row" style={{ gap: 8, marginBottom: 6 }}>
              <button type="button" className="btn ghost xs" onClick={() => nav('/ar/netting')}>← Danh sách Bù trừ công nợ</button>
              <Badge text={isApproved ? 'Đã phê duyệt · Đã ghi sổ' : 'Nháp · Chờ Checker duyệt'} css={isApproved ? 'success' : 'warning'} />
              <span className="pill">Maker: {batch.makerId}</span>
              {batch.checkerId && <span className="pill">Checker: {batch.checkerId}</span>}
            </div>
            <h1 className="card-title" style={{ fontSize: 19 }}>Chứng từ Bù trừ Công nợ 131 ↔ 331 · {batch.batchNo}</h1>
            <div className="muted" style={{ marginTop: 2 }}>
              Đối tác hai chiều: <strong>{partner ? `${partner.code} — ${partner.name}` : batch.partnerName}</strong> · Ngày cấn trừ: <strong>{fmtDate(batch.nettingDate)}</strong>
              {batch.notes ? ` · ${batch.notes}` : ''}
            </div>
          </div>
          <div className="row" style={{ gap: 6 }}>
            {batch.partnerId && (
              <button type="button" className="btn ghost sm" onClick={() => nav(`/partners/${batch.partnerId}`)}>
                <Icon name="users" size={14} /> Mở Hồ sơ Đối tác
              </button>
            )}
            <button type="button" className="btn ghost sm" onClick={() => exportCfg.onExportExcel().catch(e => flash(false, e.message))}>
              <Icon name="file" size={14} /> Xuất Excel (.xlsx)
            </button>
            <button type="button" className="btn ghost sm" onClick={() => exportCfg.onExportPdf().catch(e => flash(false, e.message))}>
              <Icon name="printer" size={14} /> In / Tải PDF
            </button>
          </div>
        </div>

        <div className="stepper">
          {steps.map((lbl, idx) => {
            const done = isApproved ? idx <= 2 : idx < curStepIdx
            const active = !isApproved && idx === curStepIdx
            return (
              <div className={`step-node ${done ? 'done' : ''} ${active ? 'active' : ''}`} key={idx}>
                <div className="step-dot">{done ? '✓' : idx + 1}</div>
                <div className="step-label">{lbl}</div>
                {idx < steps.length - 1 && <div className="step-line" />}
              </div>
            )
          })}
        </div>

        {isApproved ? (
          <div className="flash ok" style={{ marginTop: 12, marginBottom: 0 }}>
            <span>
              Chứng từ <strong>{batch.batchNo}</strong> đã được Checker <strong className="mono">{batch.checkerId}</strong> phê duyệt lúc <strong>{fmtDateTime(batch.approvedAt)}</strong> và hạch toán cân bằng giảm <strong>{fmtMoney(batch.totalOffsetAmount)}</strong> trên cả TK 131 &amp; TK 331.
            </span>
          </div>
        ) : (
          <div style={{ marginTop: 12, padding: 12, borderRadius: 10, background: 'var(--warn-bg)', border: '1px solid var(--warn-border)' }}>
            <div style={{ fontWeight: 700, color: '#92400e', marginBottom: 8 }}>
              Quy trình Phê duyệt Kiểm soát 2 cấp (Maker ≠ Checker)
            </div>
            <div className="form-grid" style={{ alignItems: 'flex-end' }}>
              <Field label="Người lập (Maker)">
                <input value={batch.makerId} readOnly style={{ background: '#f8fafc', fontWeight: 600 }} />
              </Field>
              <Field label="Người phê duyệt (Checker · phải khác Maker) *">
                <input value={checkerId} onChange={e => setCheckerId(e.target.value)} placeholder="VD: chief_acc" />
              </Field>
              <div className="row" style={{ alignItems: 'center' }}>
                <button type="button" className="btn success sm" disabled={approving || !checkerId.trim() || sameActorConflict} onClick={handleApprove}>
                  <Icon name="zap" size={14} /> {approving ? 'Đang phê duyệt...' : 'Phê duyệt & Ghi sổ 131/331'}
                </button>
              </div>
            </div>
            {sameActorConflict && (
              <div style={{ color: 'var(--err)', fontSize: 12, marginTop: 6, fontWeight: 600 }}>
                Không thể tự duyệt: Định danh Checker phải khác Maker ({batch.makerId}).
              </div>
            )}
          </div>
        )}
      </div>

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tổng giá trị bù trừ</span><span className="badge primary">131 ↔ 331</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(batch.totalOffsetAmount)}</div>
          <div className="kpi-sub"><span>Ngày chứng từ: {fmtDate(batch.nettingDate)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Bù trừ Phải thu (TK 131)</span><span className="badge info">AR Offset</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--info)' }}>{fmtMoney(batch.arOffsetAmount)}</div>
          <div className="kpi-sub"><span>Dư AR hiện tại: {fmtMoney(partner?.arNet)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Bù trừ Phải trả (TK 331)</span><span className="badge warning">AP Offset</span></div>
          <div className="kpi-val tnum" style={{ color: 'var(--warn)' }}>{fmtMoney(batch.apOffsetAmount)}</div>
          <div className="kpi-sub"><span>Dư AP hiện tại: {fmtMoney(partner?.apNet)}</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Công nợ ròng Đối tác</span><span className="badge secondary">{partner?.directionText || 'Both'}</span></div>
          <div className="kpi-val tnum">{fmtMoney(partner?.currentBalance)}</div>
          <div className="kpi-sub"><span>Khả năng cấn trừ thêm: {fmtMoney(partner?.maxOffsettable)}</span></div>
        </div>
      </div>

      <div className="tabs">
        <button type="button" className={`tab-btn ${tab === 'offset' ? 'active' : ''}`} onClick={() => setTab('offset')}>
          1. Phân tách AR ↔ AP &amp; Bút toán Sổ cái ({impactRows.length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'partner' ? 'active' : ''}`} onClick={() => setTab('partner')}>
          2. Hồ sơ Đối tác &amp; Sổ cái 131/331 ({(detail.partnerLedger || []).length})
        </button>
        <button type="button" className={`tab-btn ${tab === 'audit' ? 'active' : ''}`} onClick={() => setTab('audit')}>
          3. Nhật ký Kiểm toán ({audits.length})
        </button>
      </div>

      {tab === 'offset' && (
        <>
          <div className="charts-grid">
            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header">
                <div>
                  <h2 className="card-title">Chiều Phải thu (AR · TK 131)</h2>
                  <div className="muted">Dư nợ và tác động giảm phải thu từ chứng từ cấn trừ</div>
                </div>
                <Badge text="TK 131" css="info" />
              </div>
              <div className="dl" style={{ marginBottom: 0 }}>
                <div className="dl-item"><span className="k">Dư đầu kỳ 131</span><span className="v tnum">{fmtMoney(partner?.openingBalance)}</span></div>
                <div className="dl-item"><span className="k">Phát sinh Nợ AR</span><span className="v tnum">{fmtMoney(partner?.arDebit)}</span></div>
                <div className="dl-item"><span className="k">Phát sinh Có AR</span><span className="v tnum" style={{ color: 'var(--ok)' }}>{fmtMoney(partner?.arCredit)}</span></div>
                <div className="dl-item"><span className="k">Giảm AR lô này</span><span className="v tnum" style={{ color: 'var(--brand)', fontWeight: 800 }}>−{fmtMoney(batch.arOffsetAmount)}</span></div>
              </div>
            </div>

            <div className="card" style={{ marginBottom: 0 }}>
              <div className="card-header">
                <div>
                  <h2 className="card-title">Chiều Phải trả (AP · TK 331)</h2>
                  <div className="muted">Dư có phải trả và tác động cấn trừ song song</div>
                </div>
                <Badge text="TK 331" css="warning" />
              </div>
              <div className="dl" style={{ marginBottom: 0 }}>
                <div className="dl-item"><span className="k">Dư đầu kỳ 331</span><span className="v tnum">{fmtMoney(partner?.openingApBalance)}</span></div>
                <div className="dl-item"><span className="k">Phát sinh Nợ AP</span><span className="v tnum">{fmtMoney(partner?.apDebit)}</span></div>
                <div className="dl-item"><span className="k">Phát sinh Có AP</span><span className="v tnum" style={{ color: 'var(--ok)' }}>{fmtMoney(partner?.apCredit)}</span></div>
                <div className="dl-item"><span className="k">Giảm AP lô này</span><span className="v tnum" style={{ color: 'var(--brand)', fontWeight: 800 }}>−{fmtMoney(batch.apOffsetAmount)}</span></div>
              </div>
            </div>
          </div>

          <div className="card" style={{ marginTop: 16 }}>
            <div className="card-header">
              <div>
                <h2 className="card-title">Tác động Sổ cái kế toán ({isApproved ? 'Đã hạch toán' : 'Dự kiến khi Checker phê duyệt'})</h2>
                <div className="muted">Cặp bút toán cân bằng Nợ 331 / Có 131 ghi nhận đồng thời vào Sổ cái công nợ của đối tác</div>
              </div>
              <Badge text={isApproved ? 'Balanced · Posted' : 'Preview · Unposted'} css={isApproved ? 'success' : 'warning'} />
            </div>

            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead>
                  <tr>
                    <th>Ngày ghi sổ</th>
                    <th>Số chứng từ</th>
                    <th>Tài khoản</th>
                    <th>Chiều</th>
                    <th>Nghiệp vụ</th>
                    <th className="right">Số tiền bù trừ</th>
                    <th>Trạng thái</th>
                    <th>Người duyệt</th>
                    <th>Diễn giải</th>
                  </tr>
                </thead>
                <tbody>
                  {impactRows.map((r, idx) => (
                    <tr key={r.id ?? idx} data-no-row-detail="true">
                      <td className="muted">{fmtDate(r.entryDate)}</td>
                      <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{r.docNo}</td>
                      <td><strong>{r.accountCode}</strong></td>
                      <td><Badge text={r.directionText} css={r.directionText === 'AR' ? 'info' : 'warning'} /></td>
                      <td>{r.typeText}</td>
                      <td className="right tnum" style={{ fontWeight: 800 }}>{fmtMoney(r.amount)}</td>
                      <td><Badge text={r.statusText} css={isApproved ? 'success' : 'warning'} /></td>
                      <td className="mono muted">{r.approvedBy || 'Chờ Checker'}</td>
                      <td className="muted">{r.note || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      {tab === 'partner' && (
        <>
          {partner && (
            <div className="card">
              <div className="card-header">
                <div>
                  <h2 className="card-title">Hồ sơ Đối tác hai chiều: {partner.code} — {partner.name}</h2>
                  <div className="muted">Loại: {partner.partnerType} · Chiều công nợ: {partner.directionText} · Điều khoản thanh toán: NET {partner.paymentTermDays} ngày</div>
                </div>
                <button type="button" className="btn sm" onClick={() => nav(`/partners/${partner.id}`)}>
                  <Icon name="users" size={14} /> Đi tới Trang chi tiết Đối tác
                </button>
              </div>
              <div className="dl">
                <div className="dl-item"><span className="k">Mã số thuế</span><span className="v mono">{partner.taxCode || '—'}</span></div>
                <div className="dl-item"><span className="k">Điện thoại / Email</span><span className="v">{partner.phone || '—'} · {partner.email || '—'}</span></div>
                <div className="dl-item"><span className="k">Ngân hàng thanh toán</span><span className="v">{partner.bankName || '—'} {partner.bankAccountNo ? `(${partner.bankAccountNo})` : ''}</span></div>
                <div className="dl-item"><span className="k">Hạn mức tín dụng</span><span className="v tnum">{fmtMoney(partner.creditLimit)}</span></div>
                <div className="dl-item"><span className="k">Trạng thái tín dụng</span><span className="v"><Badge text={partner.status} css={partner.status === 'Active' ? 'success' : 'danger'} /></span></div>
                <div className="dl-item"><span className="k">Địa chỉ</span><span className="v">{partner.address || '—'}</span></div>
              </div>
              {partner.aging && (
                <div style={{ marginTop: 10 }}>
                  <div style={{ fontWeight: 700, fontSize: 12.5, marginBottom: 6 }}>Phân bổ Tuổi nợ hiện hành</div>
                  <AgingBars a={partner.aging} />
                </div>
              )}
            </div>
          )}

          <div className="card">
            <div className="card-header">
              <div>
                <h2 className="card-title">Sổ cái Công nợ AR (131) &amp; AP (331) của Đối tác</h2>
                <div className="muted">Các phát sinh gần nhất giúp Checker kiểm tra đối chiếu trước và sau khi duyệt bù trừ</div>
              </div>
            </div>

            <div className="filter-bar">
              <div className="f-item" style={{ maxWidth: 280 }}>
                <label>Tìm chứng từ, kênh, diễn giải</label>
                <input value={q} onChange={e => { setQ(e.target.value); setPage(1) }} placeholder="VD: NET-, HD-, COD..." />
              </div>
              <div className="f-item" style={{ maxWidth: 180 }}>
                <label>Chiều công nợ</label>
                <select value={dirFilter} onChange={e => { setDirFilter(e.target.value); setPage(1) }}>
                  <option value="">— Tất cả (131 &amp; 331) —</option>
                  <option value="AR">Phải thu (AR · 131)</option>
                  <option value="AP">Phải trả (AP · 331)</option>
                </select>
              </div>
            </div>

            <div className="table-wrap">
              <table data-no-row-detail="true">
                <thead>
                  <tr>
                    <th>Ngày CT</th>
                    <th>Số chứng từ</th>
                    <th>Chiều</th>
                    <th>Nghiệp vụ</th>
                    <th>Kênh</th>
                    <th className="right">Số tiền</th>
                    <th>Trạng thái khớp</th>
                    <th>Diễn giải</th>
                  </tr>
                </thead>
                <tbody>
                  {pagedLedger.items.map(e => (
                    <tr key={e.id} data-no-row-detail="true">
                      <td className="muted">{fmtDate(e.entryDate)}</td>
                      <td className="mono" style={{ fontWeight: 700, color: e.channelCode === 'NETTING' ? 'var(--brand)' : 'var(--text)' }}>{e.docNo}</td>
                      <td><Badge text={e.directionText} css={e.directionText === 'AR' ? 'info' : 'warning'} /></td>
                      <td>{e.typeText}</td>
                      <td><Badge text={e.channelCode || 'ERP'} css={e.channelCode === 'NETTING' ? 'primary' : 'secondary'} /></td>
                      <td className="right tnum" style={{ fontWeight: 700, color: e.type === 1 ? 'var(--ok)' : 'var(--err)' }}>{fmtMoney(e.amount)}</td>
                      <td className="muted">{e.matchStatusText}</td>
                      <td className="muted">{e.note || '—'}</td>
                    </tr>
                  ))}
                  {pagedLedger.items.length === 0 && (
                    <tr><td colSpan={8} className="muted center" style={{ padding: 20 }}>Chưa có dòng sổ cái nào phù hợp.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
            <Pager
              page={pagedLedger.page}
              pageSize={pagedLedger.pageSize}
              totalCount={pagedLedger.totalCount}
              totalPages={pagedLedger.totalPages}
              onPage={setPage}
              onPageSize={ps => { setPageSize(ps); setPage(1) }}
            />
          </div>
        </>
      )}

      {tab === 'audit' && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Nhật ký Kiểm toán Lô bù trừ {batch.batchNo}</h2>
              <div className="muted">Ghi vết đầy đủ người lập (Maker), người duyệt (Checker) và thời điểm ghi sổ 131/331</div>
            </div>
          </div>
          <div className="table-wrap">
            <table data-no-row-detail="true">
              <thead>
                <tr>
                  <th>Thời điểm</th>
                  <th>Thực thể</th>
                  <th>Mã lô</th>
                  <th>Hành động</th>
                  <th>Người thực hiện</th>
                  <th>Chi tiết kiểm toán</th>
                </tr>
              </thead>
              <tbody>
                {audits.map(a => (
                  <tr key={a.id} data-no-row-detail="true">
                    <td className="muted">{fmtDateTime(a.createdAt)}</td>
                    <td className="mono">{a.entityName}</td>
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{a.recordId}</td>
                    <td><Badge text={a.action} css={a.action === 'APPROVE_NETTING' ? 'success' : 'info'} /></td>
                    <td className="mono">{a.actor}</td>
                    <td>{a.details}</td>
                  </tr>
                ))}
                {audits.length === 0 && (
                  <tr><td colSpan={6} className="muted center" style={{ padding: 20 }}>Chưa có bản ghi kiểm toán riêng cho lô bù trừ này.</td></tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  )
}
