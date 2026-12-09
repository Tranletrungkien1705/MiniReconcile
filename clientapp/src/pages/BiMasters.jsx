import React, { useEffect, useMemo, useState } from 'react'
import { api, fmtDate, fmtMoney } from '../api'
import { Badge, Field, Flash, Icon, Modal, Pager } from '../components/Ui'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'

export function ReconBiPage({ refreshKey }) {
  const [bi, setBi] = useState(null)
  const [dsoBi, setDsoBi] = useState(null)
  const [reportMode, setReportMode] = useState('bi')
  const [msg, setMsg] = useState(null)

  useEffect(() => {
    Promise.all([api.reconBi(), api.dsoLeakageBi()])
      .then(([r1, r2]) => { setBi(r1.data); setDsoBi(r2.data) })
      .catch(e => setMsg({ ok: false, text: e.message }))
  }, [refreshKey])

  const biExport = useMemo(() => ({
    title: reportMode === 'leakage'
      ? 'Báo cáo DSO/CEI, Rò rỉ Sàn TMĐT & Cầu Bank 112'
      : 'Báo cáo Reconciliation BI — Đối soát 3 Chiều & Rủi ro Tuổi nợ',
    fileNameBase: reportMode === 'leakage' ? 'MiniReconcile-DSO-Leakage' : 'MiniReconcile-BI',
    onExportExcel: () => reportMode === 'leakage' ? api.exportLeakageBiExcel() : api.exportBiExcel(),
    onExportPdf: () => reportMode === 'leakage' ? api.exportLeakageBiPdf() : api.exportBiPdf()
  }), [reportMode])
  useVinaPageExport(biExport, [biExport])

  if (msg && !bi) return <Flash msg={msg} />
  if (!bi) return <div className="card"><p className="muted">Đang tổng hợp báo cáo Reconciliation BI...</p></div>

  const s = bi.summary
  const ds = dsoBi?.summary
  const br = dsoBi?.bankReconBridge112
  const pct = Math.min(100, Math.max(0, s.matchRatePct || 0))
  const r = 46
  const circ = 2 * Math.PI * r
  const dash = (pct / 100) * circ

  const maxBucketVal = Math.max(1, ...(bi.agingRiskDistribution || []).flatMap(x => [x.ar || 0, x.ap || 0]))

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Báo cáo Reconciliation BI — Đối soát 3 Chiều, DSO/CEI &amp; Rò rỉ Doanh thu</h1>
            <div className="muted">Phân tích STP Auto-Match đa kênh, Waterfall 7 lớp Sàn TMĐT, COD SLA, Cầu Bank 112 &amp; Dự báo dòng tiền 90 ngày</div>
          </div>
          <div className="tabs" style={{ marginBottom: 0 }}>
            <button type="button" className={`tab-btn ${reportMode === 'bi' ? 'active' : ''}`} onClick={() => setReportMode('bi')}>BI Đối soát 3 Chiều</button>
            <button type="button" className={`tab-btn ${reportMode === 'leakage' ? 'active' : ''}`} onClick={() => setReportMode('leakage')}>DSO · Rò rỉ · Cầu 112</button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Match Rate / STP Auto</span><span className="kpi-icon"><Icon name="threeway" size={16} /></span></div>
            <div className="kpi-val" style={{ color: 'var(--brand)' }}>{s.matchRatePct}% <span className="muted" style={{ fontSize: 13 }}>/ STP {ds?.stpRatePct ?? 0}%</span></div>
            <div className="kpi-sub"><span>{s.matchedThreeWayLines}/{s.totalThreeWayLines} chứng từ</span><span className="delta-up">Value {ds?.matchValueRatePct ?? 0}%</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">DSO &amp; Hiệu suất Thu (CEI)</span><span className="kpi-icon"><Icon name="aging" size={16} /></span></div>
            <div className="kpi-val">{ds?.dsoDays ?? 0} ngày</div>
            <div className="kpi-sub"><span>CEI: <strong>{ds?.ceiPct ?? 100}%</strong></span><span className="badge primary">Open {fmtMoney(s.netExposure)}</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Tiền treo 3388 &amp; Rò rỉ Sàn/COD</span><span className="kpi-icon"><Icon name="dispute" size={16} /></span></div>
            <div className="kpi-val" style={{ color: 'var(--err)' }}>{fmtMoney((ds?.unidentifiedCash3388Value || 0) + (ds?.totalLeakageValue || 0))}</div>
            <div className="kpi-sub"><span>{ds?.unidentifiedCash3388Count ?? 0} món 3388 ({ds?.overdue3388Over48hCount ?? 0} &gt;48h)</span><span className="badge danger">Risk</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Dispute SLA &amp; VAT ≥5tr</span><span className="kpi-icon"><Icon name="bar" size={16} /></span></div>
            <div className="kpi-val" style={{ color: 'var(--ok)' }}>{s.disputeSlaResolutionRatePct}%</div>
            <div className="kpi-sub"><span>VAT CK: {ds?.vatOver5MCompliantCount ?? 0}/{ds?.vatOver5MCount ?? 0}</span><span>TB: {s.avgResolutionHours}h</span></div>
          </div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header"><h2 className="card-title">Biểu đồ SVG — Tỷ lệ Khớp lệnh 3 Chiều &amp; Kênh Nguồn</h2></div>
          <div className="row" style={{ gap: 22, alignItems: 'center', flexWrap: 'nowrap' }}>
            <svg width="130" height="130" viewBox="0 0 120 120" style={{ flexShrink: 0 }}>
              <circle cx="60" cy="60" r={r} fill="none" stroke="#e2e8f0" strokeWidth="14" />
              <circle cx="60" cy="60" r={r} fill="none" stroke="#4338ca" strokeWidth="14"
                strokeDasharray={`${dash} ${circ - dash}`} transform="rotate(-90 60 60)" strokeLinecap="round" />
              <text x="60" y="57" textAnchor="middle" fontSize="18" fontWeight="800" fill="#0f172a">{pct}%</text>
              <text x="60" y="74" textAnchor="middle" fontSize="10" fill="#64748b">3-Way Match</text>
            </svg>
            <div style={{ flex: 1, minWidth: 0 }}>
              {(bi.sourceBreakdown || []).map(src => (
                <div className="bar-row" key={src.source}>
                  <div className="bar-lbl">{src.source}</div>
                  <div className="bar-track"><div className="bar-fill" style={{ width: `${Math.max(4, src.matchPct)}%`, background: src.disputed > 0 ? '#d97706' : '#059669' }} /></div>
                  <div className="bar-val">{src.matchPct}% ({src.matched}/{src.total})</div>
                </div>
              ))}
            </div>
          </div>
        </div>

        <div className="card">
          <div className="card-header"><h2 className="card-title">Phân bổ Rủi ro Tuổi nợ AR vs AP (SVG Bar)</h2></div>
          <svg width="100%" height="190" viewBox="0 0 520 185" role="img" aria-label="Biểu đồ tuổi nợ AR và AP">
            {(bi.agingRiskDistribution || []).map((b, i) => {
              const gx = 20 + i * 98
              const arH = Math.round(((b.ar || 0) / maxBucketVal) * 115)
              const apH = Math.round(((b.ap || 0) / maxBucketVal) * 115)
              return (
                <g key={b.bucket}>
                  <rect x={gx} y={145 - arH} width="32" height={Math.max(3, arH)} rx="4" fill="#4338ca" />
                  <rect x={gx + 36} y={145 - apH} width="32" height={Math.max(3, apH)} rx="4" fill="#0284c7" />
                  <text x={gx + 34} y="164" textAnchor="middle" fontSize="11" fontWeight="600" fill="#475569">{b.bucket}</text>
                  <text x={gx + 34} y="178" textAnchor="middle" fontSize="9.5" fill="#64748b">{Math.round((b.ar || 0) / 1_000_000)}M / {Math.round((b.ap || 0) / 1_000_000)}M</text>
                </g>
              )
            })}
          </svg>
          <div className="row muted" style={{ justifyContent: 'center', fontSize: 11.5 }}>
            <span><span style={{ display: 'inline-block', width: 10, height: 10, background: '#4338ca', borderRadius: 2, marginRight: 4 }} />Phải thu AR (131)</span>
            <span><span style={{ display: 'inline-block', width: 10, height: 10, background: '#0284c7', borderRadius: 2, marginRight: 4 }} />Phải trả AP (331)</span>
          </div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header"><h2 className="card-title">Chênh lệch chưa giải quyết theo Sàn / Ngân hàng</h2></div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Kênh nguồn</th><th className="right">Số Ticket</th><th className="right">Quá SLA</th><th className="right">Giá trị lệch (VND)</th></tr></thead>
              <tbody>
                {(bi.discrepancyByChannel || []).map(c => (
                  <tr key={c.channel}>
                    <td><Badge text={c.channel} css="primary" /></td>
                    <td className="right tnum">{c.ticketCount}</td>
                    <td className="right tnum">{c.breachedCount > 0 ? <Badge text={`${c.breachedCount} quá hạn`} css="danger" /> : '0'}</td>
                    <td className="right tnum" style={{ fontWeight: 700, color: 'var(--err)' }}>{fmtMoney(c.discrepancyValue)}</td>
                  </tr>
                ))}
                {(bi.discrepancyByChannel || []).length === 0 && <tr><td colSpan={4} className="muted center" style={{ padding: 16 }}>Không có chênh lệch đang mở.</td></tr>}
              </tbody>
            </table>
          </div>
        </div>

        <div className="card">
          <div className="card-header"><h2 className="card-title">Trạng thái Pipeline Xử lý Tranh chấp</h2></div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Trạng thái</th><th className="right">Số lượng</th><th className="right">Giá trị (VND)</th></tr></thead>
              <tbody>
                {(bi.disputePipeline || []).map(p => (
                  <tr key={p.status}>
                    <td><Badge text={p.label} css={p.css} /></td>
                    <td className="right tnum" style={{ fontWeight: 700 }}>{p.count}</td>
                    <td className="right tnum">{fmtMoney(p.amount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      {dsoBi && (
        <>
          <div className="card">
            <div className="card-header">
              <div>
                <h2 className="card-title">Waterfall 7 Lớp Doanh thu Sàn TMĐT (GMV → Phí → Thuế NĐ117 → Thực về TK 112)</h2>
                <div className="muted">Kiểm soát đối chiếu chênh lệch phí hoa hồng, thanh toán, PiShip &amp; thuế sàn giữ hộ NĐ 117/2025</div>
              </div>
            </div>
            <div className="table-wrap">
              <table>
                <thead><tr><th>Sàn TMĐT</th><th className="right">Phiên</th><th className="right">GMV</th><th className="right">Voucher Shop</th><th className="right">Hoa hồng</th><th className="right">Phí TT</th><th className="right">Phí DV/PiShip</th><th className="right">Thuế NĐ117</th><th className="right">Net Kỳ vọng</th><th className="right">Thực về 112</th><th className="right">Rò rỉ phí</th></tr></thead>
                <tbody>
                  {(dsoBi.marketplaceWaterfall || []).map(w => (
                    <tr key={w.channelCode}>
                      <td><Badge text={w.channelCode} css="primary" /></td>
                      <td className="right tnum">{w.orderCount}</td>
                      <td className="right tnum">{fmtMoney(w.gmv)}</td>
                      <td className="right tnum muted">{fmtMoney(w.sellerVoucher)}</td>
                      <td className="right tnum">{fmtMoney(w.commissionFee)}</td>
                      <td className="right tnum">{fmtMoney(w.paymentFee)}</td>
                      <td className="right tnum">{fmtMoney(w.serviceFee)}</td>
                      <td className="right tnum">{fmtMoney(w.withheldTaxNd117)}</td>
                      <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(w.netExpected)}</td>
                      <td className="right tnum" style={{ color: 'var(--ok)', fontWeight: 700 }}>{fmtMoney(w.realizedBank112)}</td>
                      <td className="right tnum" style={{ color: w.leakageAmount > 0 ? 'var(--err)' : 'var(--ok)', fontWeight: 700 }}>{fmtMoney(w.leakageAmount)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="charts-grid">
            <div className="card">
              <div className="card-header"><h2 className="card-title">Đối soát COD Đơn vị Vận chuyển &amp; SLA</h2></div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>NVC</th><th>SLA</th><th className="right">Net Kỳ vọng</th><th className="right">Đang giữ COD</th><th className="right">Quá SLA</th><th className="right">Tuân thủ</th></tr></thead>
                  <tbody>
                    {(dsoBi.codAudit || []).map(c => (
                      <tr key={c.carrierCode}>
                        <td className="mono" style={{ fontWeight: 700 }}>{c.carrierCode}</td>
                        <td>T+{c.codSlaDays}</td>
                        <td className="right tnum">{fmtMoney(c.netExpected)}</td>
                        <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(c.inCustodyCod)}</td>
                        <td className="right tnum">{c.overSlaCount > 0 ? <Badge text={`${c.overSlaCount} lô`} css="danger" /> : '0'}</td>
                        <td className="right tnum" style={{ fontWeight: 700, color: c.slaCompliantPct >= 95 ? 'var(--ok)' : 'var(--warn)' }}>{c.slaCompliantPct}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            {br && (
              <div className="card">
                <div className="card-header"><h2 className="card-title">Cầu Đối chiếu Ngân hàng 112 (Bank Reconciliation Bridge)</h2></div>
                <div className="dl">
                  <div className="dl-item"><span className="k">(A) Số dư cuối Sao kê NH</span><span className="v tnum">{fmtMoney(br.statementClosingA)}</span></div>
                  <div className="dl-item"><span className="k">(B) Tiền đang chuyển / Chưa về 112</span><span className="v tnum" style={{ color: 'var(--info)' }}>+{fmtMoney(br.inTransitB)}</span></div>
                  <div className="dl-item"><span className="k">(C) UNC đã xuất chưa trừ NH</span><span className="v tnum">-{fmtMoney(br.unpresentedC)}</span></div>
                  <div className="dl-item"><span className="k">(D) Tiền treo 3388 chưa định danh</span><span className="v tnum" style={{ color: 'var(--warn)' }}>-{fmtMoney(br.suspense3388D)}</span></div>
                  <div className="dl-item"><span className="k">(E) Số dư Sổ cái TK 112 ({br.formulaText})</span><span className="v tnum" style={{ color: 'var(--brand)', fontWeight: 800 }}>{fmtMoney(br.ledger112E)}</span></div>
                  <div className="dl-item"><span className="k">Chênh lệch Cầu đối chiếu</span><span className="v tnum" style={{ color: br.bridgeGap === 0 ? 'var(--ok)' : 'var(--err)' }}>{fmtMoney(br.bridgeGap)}</span></div>
                </div>
              </div>
            )}
          </div>

          <div className="charts-grid">
            <div className="card">
              <div className="card-header"><h2 className="card-title">Dự báo Dòng tiền Ròng 90 Ngày (AR Inflow vs AP Outflow)</h2></div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Kỳ dự báo</th><th className="right">Phải thu dự kiến (AR)</th><th className="right">Phải trả đến hạn (AP)</th><th className="right">Dòng tiền Ròng</th></tr></thead>
                  <tbody>
                    {(dsoBi.cashForecast90Days || []).map(f => (
                      <tr key={f.bucketLabel}>
                        <td style={{ fontWeight: 600 }}>{f.bucketLabel}</td>
                        <td className="right tnum" style={{ color: 'var(--ok)' }}>+{fmtMoney(f.expectedArInflow)}</td>
                        <td className="right tnum" style={{ color: 'var(--err)' }}>-{fmtMoney(f.scheduledApOutflow)}</td>
                        <td className="right tnum" style={{ fontWeight: 700, color: f.netCashFlow >= 0 ? 'var(--brand)' : 'var(--err)' }}>{fmtMoney(f.netCashFlow)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            <div className="card">
              <div className="card-header"><h2 className="card-title">Kiểm soát Chứng từ Không dùng Tiền mặt ≥ 5 Triệu (NĐ 181/2025)</h2></div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Số CT</th><th>Đối tác</th><th className="right">Số tiền</th><th>Trạng thái Bank 112</th></tr></thead>
                  <tbody>
                    {(dsoBi.vatCompliance5M || []).slice(0, 8).map(v => (
                      <tr key={v.ledgerId}>
                        <td className="mono">{v.docNo}</td>
                        <td className="cell-ellipsis" style={{ maxWidth: 160 }}>{v.partnerName}</td>
                        <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(v.amount)}</td>
                        <td><Badge text={v.matchedBank112 ? 'Đạt ĐK CK' : 'Chưa khớp 112'} css={v.matchedBank112 ? 'success' : 'danger'} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </>
      )}
    </>
  )
}

export function ToleranceRulesPage() {
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [modal, setModal] = useState(null)
  const [dryRun, setDryRun] = useState(null)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    const r = await api.toleranceRules({ q, page: p, pageSize: ps })
    setData(r.data)
  }
  useEffect(() => { load(page, pageSize) }, [page, pageSize])

  const runDry = async (id) => {
    try {
      const r = await api.dryRunRule(id)
      setDryRun(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const rows = data.items || []
  const tolExport = useMemo(() => ({
    title: 'Quy tắc Ngưỡng Dung sai Khớp lệnh 3 Chiều',
    fileNameBase: 'MiniReconcile-ToleranceRules',
    onExportExcel: () => api.exportTableExcel({
      title: 'Quy tắc Dung sai', fileName: 'MiniReconcile-ToleranceRules.xlsx',
      headers: ['Ưu tiên', 'Mã Rule', 'Tên quy tắc', 'Phạm vi', 'Dung sai VND', 'Dung sai %', 'Cửa sổ ngày', 'TK Phí'],
      rows: rows.map(r => [r.priority, r.code, r.name, r.scope, r.maxAmountToleranceVnd, r.maxPctTolerance, r.dateWindowDays, r.glAccountCode])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: 'QUY TẮC NGƯỠNG DUNG SAI KHỚP LỆNH', fileName: 'MiniReconcile-ToleranceRules.pdf',
      headers: ['Ưu tiên', 'Mã Rule', 'Tên quy tắc', 'Phạm vi', 'Dung sai VND', 'TK Phí'],
      rows: rows.map(r => [`#${r.priority}`, r.code, r.name, r.scope, fmtMoney(r.maxAmountToleranceVnd), r.glAccountCode])
    })
  }), [rows])
  useVinaPageExport(tolExport, [tolExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Quy tắc Ngưỡng Dung sai Khớp lệnh 3 Chiều (Tolerance Rules)</h1>
            <div className="muted">Cấu hình sai số VND, tỷ lệ %, cửa sổ lệch ngày, chạy thử Dry-Run không ghi DB và tài khoản tự hạch toán phí</div>
          </div>
          <div className="row">
            <button type="button" className="btn sm" onClick={() => setModal({ code: '', name: '', scope: 'All', priority: 1, maxAmountToleranceVnd: 5000, maxPctTolerance: 0.5, dateWindowDays: 3, autoWriteOffFeeDiff: true, glAccountCode: '6425', isActive: true })}><Icon name="plus" size={14} /> Thêm quy tắc</button>
          </div>
        </div>

        <div className="filter-bar">
          <div className="f-item" style={{ maxWidth: 280 }}>
            <label>Tìm mã hoặc tên quy tắc</label>
            <input value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && (setPage(1), load(1, pageSize))} />
          </div>
          <button type="button" className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}><Icon name="search" size={14} /> Lọc</button>
        </div>

        <div className="table-wrap">
          <table>
            <thead><tr><th>Ưu tiên</th><th>Mã Rule</th><th>Tên quy tắc</th><th>Phạm vi</th><th className="right">Dung sai (VND)</th><th className="right">Dung sai (%)</th><th className="right">Cửa sổ ngày</th><th>TK Phí</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
            <tbody>
              {rows.map(r => (
                <tr key={r.id}>
                  <td className="tnum">#{r.priority}</td>
                  <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{r.code}</td>
                  <td style={{ fontWeight: 600 }}>{r.name}</td>
                  <td><Badge text={r.scope} css="primary" /></td>
                  <td className="right tnum">{fmtMoney(r.maxAmountToleranceVnd)}</td>
                  <td className="right tnum">{r.maxPctTolerance}%</td>
                  <td className="right tnum">±{r.dateWindowDays} ngày</td>
                  <td className="mono">TK {r.glAccountCode}</td>
                  <td><Badge text={r.isActive ? 'Đang bật' : 'Tạm tắt'} css={r.isActive ? 'success' : 'secondary'} /></td>
                  <td className="right">
                    <div className="row" style={{ justifyContent: 'flex-end', gap: 4 }}>
                      <button type="button" className="btn ghost xs" onClick={() => runDry(r.id)}>Dry-Run</button>
                      <button type="button" className="btn gray xs" onClick={() => setModal({ ...r })}><Icon name="edit" size={12} /></button>
                      <button type="button" className="btn gray xs" onClick={async () => { if (!confirm(`Xóa rule ${r.code}?`)) return; await api.deleteToleranceRule(r.id); load() }}><Icon name="trash" size={12} /></button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {dryRun && (
        <Modal title={`Kết quả Chạy thử (Dry-Run) Rule ${dryRun.ruleCode}`} wide onClose={() => setDryRun(null)} footer={
          <button type="button" className="btn gray sm" onClick={() => setDryRun(null)}>Đóng Preview</button>
        }>
          <div className="dl" style={{ marginBottom: 12 }}>
            <div className="dl-item"><span className="k">Ứng viên khớp</span><span className="v tnum">{dryRun.candidateCount} nhóm</span></div>
            <div className="dl-item"><span className="k">Exact / Tol / Multi</span><span className="v tnum">{dryRun.exactCount} / {dryRun.withinToleranceCount} / {dryRun.multiMatchCount}</span></div>
            <div className="dl-item"><span className="k">Vượt ngưỡng (Ticket)</span><span className="v tnum" style={{ color: 'var(--err)' }}>{dryRun.discrepancyCount}</span></div>
            <div className="dl-item"><span className="k">Tổng giá trị khớp</span><span className="v tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(dryRun.totalCandidateValue)}</span></div>
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Phân loại</th><th>Kênh</th><th>Mã NH</th><th>Đơn Sàn/COD</th><th>Sổ cái</th><th className="right">Chênh lệch</th><th>Giải thích</th></tr></thead>
              <tbody>
                {(dryRun.candidates || []).map((c, idx) => (
                  <tr key={idx}>
                    <td><Badge text={c.matchType} css={c.matchType === 'Discrepancy' ? 'danger' : c.matchType === 'Exact' ? 'success' : 'info'} /></td>
                    <td>{c.channel}</td>
                    <td className="mono">{c.bankRefs}</td>
                    <td className="mono">{c.platformOrderCode}</td>
                    <td className="mono">{c.ledgerDocNo}</td>
                    <td className="right tnum">{fmtMoney(c.variance)}</td>
                    <td className="muted">{c.note}</td>
                  </tr>
                ))}
                {(dryRun.candidates || []).length === 0 && <tr><td colSpan={7} className="muted center" style={{ padding: 16 }}>Không còn dòng Unmatched nào khớp theo bộ quy tắc này.</td></tr>}
              </tbody>
            </table>
          </div>
        </Modal>
      )}

      {modal && (
        <Modal title={modal.id ? `Sửa quy tắc ${modal.code}` : 'Thêm quy tắc dung sai mới'} onClose={() => setModal(null)} footer={
          <>
            <button type="button" className="btn gray sm" onClick={() => setModal(null)}>Hủy</button>
            <button type="button" className="btn sm" onClick={async () => {
              try {
                const payload = { ...modal, priority: Number(modal.priority) || 1, maxAmountToleranceVnd: Number(modal.maxAmountToleranceVnd) || 0, maxPctTolerance: Number(modal.maxPctTolerance) || 0, dateWindowDays: Number(modal.dateWindowDays) || 3 }
                const r = modal.id ? await api.updateToleranceRule(modal.id, payload) : await api.createToleranceRule(payload)
                setMsg({ ok: true, text: r.data.msg }); setModal(null); load()
              } catch (e) { setMsg({ ok: false, text: e.message }) }
            }}>Lưu quy tắc</button>
          </>
        }>
          <div className="form-grid">
            <Field label="Mã Rule"><input disabled={!!modal.id} placeholder="VD: TOL-BANK-02" value={modal.code} onChange={e => setModal({ ...modal, code: e.target.value })} /></Field>
            <Field label="Tên quy tắc *"><input value={modal.name} onChange={e => setModal({ ...modal, name: e.target.value })} /></Field>
            <Field label="Phạm vi"><select value={modal.scope} onChange={e => setModal({ ...modal, scope: e.target.value })}><option value="All">All (Tất cả)</option><option value="Bank">Bank (Ngân hàng 112)</option><option value="Marketplace">Marketplace (Sàn TMĐT)</option><option value="COD">COD (Vận chuyển)</option></select></Field>
            <Field label="Thứ tự ưu tiên"><input type="number" value={modal.priority} onChange={e => setModal({ ...modal, priority: e.target.value })} /></Field>
            <Field label="Dung sai tối đa (VND)"><input type="number" value={modal.maxAmountToleranceVnd} onChange={e => setModal({ ...modal, maxAmountToleranceVnd: e.target.value })} /></Field>
            <Field label="Dung sai (%)"><input type="number" step="0.01" value={modal.maxPctTolerance} onChange={e => setModal({ ...modal, maxPctTolerance: e.target.value })} /></Field>
            <Field label="Cửa sổ lệch ngày (±)"><input type="number" value={modal.dateWindowDays} onChange={e => setModal({ ...modal, dateWindowDays: e.target.value })} /></Field>
            <Field label="TK hạch toán phí"><input value={modal.glAccountCode} onChange={e => setModal({ ...modal, glAccountCode: e.target.value })} /></Field>
          </div>
        </Modal>
      )}
    </>
  )
}

export function OrgsPage({ onSwitched }) {
  const [data, setData] = useState({ items: [], totalCount: 0, page: 1, pageSize: 15, totalPages: 1 })
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [modal, setModal] = useState(null)
  const [f, setF] = useState({ code: '', name: '', taxCode: '', address: '', accountingStandard: 'TT200', defaultCurrency: 'VND', legalRepName: '' })
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    const r = await api.orgs({ q, page: p, pageSize: ps })
    setData(r.data)
  }
  useEffect(() => { load(page, pageSize) }, [page, pageSize])

  const switchTo = async (id) => {
    try {
      const r = await api.switchOrg(id)
      setMsg({ ok: true, text: r.data.msg })
      await load()
      onSwitched?.()
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const orgItems = data.items || []
  const orgExport = useMemo(() => ({
    title: 'Danh sách Tổ chức & Pháp nhân (Multi-Tenant)',
    fileNameBase: 'MiniReconcile-Orgs',
    onExportExcel: () => api.exportTableExcel({
      title: 'Danh sách Tổ chức', fileName: 'MiniReconcile-Orgs.xlsx',
      headers: ['Mã Org', 'Tên đơn vị', 'MST', 'Chế độ KT', 'Trạng thái'],
      rows: orgItems.map(o => [o.code || 'HQ-HN', o.name, o.taxCode || '', o.accountingStandard, o.isActive ? 'Hoạt động' : 'Tạm khóa'])
    }),
    onExportPdf: () => api.exportTablePdf({
      title: 'DANH SÁCH PHÁP NHÂN / MULTI-TENANT', fileName: 'MiniReconcile-Orgs.pdf',
      headers: ['Mã Org', 'Tên đơn vị', 'MST', 'Chế độ KT'],
      rows: orgItems.map(o => [o.code || 'HQ-HN', o.name, o.taxCode || '—', o.accountingStandard])
    })
  }), [orgItems])
  useVinaPageExport(orgExport, [orgExport])

  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header"><h1 className="card-title">Tạo Pháp nhân / Đơn vị Kế toán (Multi-Tenant Org)</h1></div>
        <div className="form-grid" style={{ alignItems: 'flex-end' }}>
          <Field label="Mã Org"><input placeholder="VD: CN-DN" value={f.code} onChange={e => setF({ ...f, code: e.target.value })} /></Field>
          <Field label="Tên đơn vị / công ty *"><input placeholder="VD: Chi nhánh Đà Nẵng" value={f.name} onChange={e => setF({ ...f, name: e.target.value })} /></Field>
          <Field label="Mã số thuế"><input value={f.taxCode} onChange={e => setF({ ...f, taxCode: e.target.value })} /></Field>
          <Field label="Chế độ kế toán"><select value={f.accountingStandard} onChange={e => setF({ ...f, accountingStandard: e.target.value })}><option value="TT200">TT 200/2014/TT-BTC</option><option value="TT133">TT 133/2016/TT-BTC</option></select></Field>
          <div><button type="button" className="btn sm" onClick={async () => {
            try {
              const r = await api.createOrg(f)
              setF({ code: '', name: '', taxCode: '', address: '', accountingStandard: 'TT200', defaultCurrency: 'VND', legalRepName: '' })
              setMsg({ ok: true, text: r.data.msg }); load(); onSwitched?.()
            } catch (e) { setMsg({ ok: false, text: e.message }) }
          }}><Icon name="plus" size={14} /> Tạo đơn vị</button></div>
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h2 className="card-title">Danh sách Tổ chức &amp; Chuyển đổi Tenant</h2>
          <div className="row">
            <input style={{ width: 200 }} placeholder="Tìm tên/mã tổ chức..." value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
            <button type="button" className="btn ghost sm" onClick={() => load(1, pageSize)}><Icon name="search" size={14} /></button>
          </div>
        </div>
        <div className="table-wrap">
          <table>
            <thead><tr><th>Mã Org</th><th>Tên đơn vị</th><th>MST / Chế độ KT</th><th>API Key (Masked)</th><th>Trạng thái</th><th className="right">Thao tác</th></tr></thead>
            <tbody>
              {(data.items || []).map(o => (
                <tr key={o.id}>
                  <td className="mono" style={{ fontWeight: 700 }}>{o.code || 'HQ-HN'}</td>
                  <td><strong>{o.name}</strong> {o.current && <Badge text="Đang chọn" css="success" />}</td>
                  <td className="mono muted">{o.taxCode || '—'} · {o.accountingStandard}</td>
                  <td className="mono muted">{o.apiKeyMasked}</td>
                  <td><Badge text={o.isActive ? 'Hoạt động' : 'Tạm khóa'} css={o.isActive ? 'primary' : 'secondary'} /></td>
                  <td className="right">
                    <div className="row" style={{ justifyContent: 'flex-end', gap: 5 }}>
                      {!o.current && <button type="button" className="btn sm" onClick={() => switchTo(o.id)}>Chuyển sang Org này</button>}
                      <button type="button" className="btn gray xs" title="Sửa" onClick={() => setModal({ ...o })}><Icon name="edit" size={12} /></button>
                      <button type="button" className="btn ghost xs" onClick={async () => {
                        const r = await api.rotateOrgKey(o.id)
                        setMsg({ ok: true, text: `API Key mới: ${r.data.apiKeyMasked}` }); load()
                      }}>Xoay Key</button>
                      <button type="button" className="btn gray xs" title="Xóa" onClick={async () => {
                        if (!confirm(`Xóa tổ chức ${o.name}?`)) return
                        try { const r = await api.deleteOrg(o.id); setMsg({ ok: true, text: r.data.msg }); load(); onSwitched?.() }
                        catch (e) { setMsg({ ok: false, text: e.message }) }
                      }}><Icon name="trash" size={12} /></button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <Pager page={data.page} pageSize={pageSize} totalCount={data.totalCount} totalPages={data.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {modal && (
        <Modal title={`Sửa thông tin tổ chức ${modal.code}`} onClose={() => setModal(null)} footer={
          <>
            <button type="button" className="btn gray sm" onClick={() => setModal(null)}>Hủy</button>
            <button type="button" className="btn sm" onClick={async () => {
              try {
                const r = await api.updateOrg(modal.id, modal)
                setMsg({ ok: true, text: r.data.msg }); setModal(null); load(); onSwitched?.()
              } catch (e) { setMsg({ ok: false, text: e.message }) }
            }}>Lưu tổ chức</button>
          </>
        }>
          <div className="form-grid">
            <Field label="Mã Org"><input value={modal.code} onChange={e => setModal({ ...modal, code: e.target.value })} /></Field>
            <Field label="Tên đơn vị *"><input value={modal.name} onChange={e => setModal({ ...modal, name: e.target.value })} /></Field>
            <Field label="Mã số thuế"><input value={modal.taxCode || ''} onChange={e => setModal({ ...modal, taxCode: e.target.value })} /></Field>
            <Field label="Chế độ kế toán"><select value={modal.accountingStandard} onChange={e => setModal({ ...modal, accountingStandard: e.target.value })}><option value="TT200">TT200</option><option value="TT133">TT133</option></select></Field>
            <Field label="Người đại diện ký"><input value={modal.legalRepName || ''} onChange={e => setModal({ ...modal, legalRepName: e.target.value })} /></Field>
            <Field label="Email"><input value={modal.email || ''} onChange={e => setModal({ ...modal, email: e.target.value })} /></Field>
            <div style={{ gridColumn: '1 / -1' }}><Field label="Địa chỉ"><input value={modal.address || ''} onChange={e => setModal({ ...modal, address: e.target.value })} /></Field></div>
          </div>
        </Modal>
      )}
    </>
  )
}
