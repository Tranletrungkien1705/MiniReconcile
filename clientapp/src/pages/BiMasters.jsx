import React, { useEffect, useState } from 'react'
import { api, fmtMoney } from '../api'
import { Badge, Field, Flash, Icon, Modal, Pager } from '../components/Ui'

export function ReconBiPage({ refreshKey }) {
  const [bi, setBi] = useState(null)
  const [msg, setMsg] = useState(null)

  useEffect(() => {
    api.reconBi().then(r => setBi(r.data)).catch(e => setMsg({ ok: false, text: e.message }))
  }, [refreshKey])

  if (msg && !bi) return <Flash msg={msg} />
  if (!bi) return <div className="card"><p className="muted">Đang tổng hợp báo cáo Reconciliation BI...</p></div>

  const s = bi.summary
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
            <h1 className="card-title">Báo cáo Reconciliation BI — Đối soát 3 Chiều, Phơi nhiễm AR/AP &amp; SLA</h1>
            <div className="muted">Phân tích tỷ lệ khớp lệnh đa kênh, rủi ro tuổi nợ TT48 và hiệu quả thu hồi chênh lệch</div>
          </div>
          <div className="row">
            <button type="button" className="btn ghost sm" onClick={() => api.exportBiExcel().catch(e => setMsg({ ok: false, text: e.message }))}><Icon name="file" size={14} /> Xuất BI Excel (.xlsx)</button>
            <button type="button" className="btn sm" onClick={() => api.exportBiPdf().catch(e => setMsg({ ok: false, text: e.message }))}><Icon name="printer" size={14} /> Xuất BI PDF</button>
          </div>
        </div>

        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Match Rate 3 Chiều</span><span className="kpi-icon"><Icon name="threeway" size={16} /></span></div>
            <div className="kpi-val" style={{ color: 'var(--brand)' }}>{s.matchRatePct}%</div>
            <div className="kpi-sub"><span>{s.matchedThreeWayLines}/{s.totalThreeWayLines} chứng từ</span><span className="delta-up">Auto + Tol</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Open AR / AP Exposure</span><span className="kpi-icon"><Icon name="aging" size={16} /></span></div>
            <div className="kpi-val">{fmtMoney(s.netExposure)}</div>
            <div className="kpi-sub"><span>AR: {fmtMoney(s.openArExposure)}</span><span>AP: {fmtMoney(s.openApExposure)}</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Giá trị lệch chưa xử lý</span><span className="kpi-icon"><Icon name="dispute" size={16} /></span></div>
            <div className="kpi-val" style={{ color: 'var(--err)' }}>{fmtMoney(s.unresolvedDiscrepancyValue)}</div>
            <div className="kpi-sub"><span>{s.openDisputeCount} ticket đang mở</span><span className="badge danger">Risk</span></div>
          </div>
          <div className="kpi">
            <div className="kpi-top"><span className="kpi-label">Dispute SLA Resolution</span><span className="kpi-icon"><Icon name="bar" size={16} /></span></div>
            <div className="kpi-val" style={{ color: 'var(--ok)' }}>{s.disputeSlaResolutionRatePct}%</div>
            <div className="kpi-sub"><span>Đóng {s.disputeResolvedCount}/{s.disputeTotalCount}</span><span>TB: {s.avgResolutionHours}h</span></div>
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
    </>
  )
}

export function ToleranceRulesPage() {
  const [data, setData] = useState({ items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 })
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [modal, setModal] = useState(null)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize) => {
    const r = await api.toleranceRules({ q, page: p, pageSize: ps })
    setData(r.data)
  }
  useEffect(() => { load(page, pageSize) }, [page, pageSize])

  const rows = data.items || []
  return (
    <>
      <Flash msg={msg} />
      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Quy tắc Ngưỡng Dung sai Khớp lệnh 3 Chiều (Tolerance Rules)</h1>
            <div className="muted">Cấu hình sai số VND, tỷ lệ %, cửa sổ lệch ngày và tài khoản tự động hạch toán phí</div>
          </div>
          <button type="button" className="btn sm" onClick={() => setModal({ code: '', name: '', scope: 'All', priority: 1, maxAmountToleranceVnd: 5000, maxPctTolerance: 0.5, dateWindowDays: 3, autoWriteOffFeeDiff: true, glAccountCode: '6425', isActive: true })}><Icon name="plus" size={14} /> Thêm quy tắc</button>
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
            <input style={{ width: 220 }} placeholder="Tìm tên/mã tổ chức..." value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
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
