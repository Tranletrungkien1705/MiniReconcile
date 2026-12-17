import React, { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, fmtDate, fmtMoney } from '../api'
import { AgingBars, Badge, Drawer, Flash, Icon, Pager } from '../components/Ui'
import { VinaWorkflowMap } from '../vinacore-ui/components/VinaWorkflowMap'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'

export function Dashboard({ refreshKey, onOpenPartner, onNewStatement }) {
  const nav = useNavigate()
  const [d, setD] = useState(null)
  const [bi, setBi] = useState(null)
  const [wf, setWf] = useState(null)
  const [err, setErr] = useState(null)

  useEffect(() => {
    Promise.all([api.dashboard(), api.reconBi(), api.workflowSummary().catch(() => ({ data: null }))])
      .then(([r1, r2, r3]) => { setD(r1.data); setBi(r2.data); setWf(r3?.data || null); setErr(null) })
      .catch(e => setErr(e.message))
  }, [refreshKey])

  const s = bi?.summary
  const dashConfig = useMemo(() => ({
    title: 'Điều hành Đối soát 3 Chiều & Công nợ AR/AP',
    fileNameBase: 'MiniReconcile-DieuHanh-TongHop',
    onExportExcel: () => api.exportExcel(),
    onExportPdf: () => api.exportPdf()
  }), [])
  useVinaPageExport(dashConfig, [dashConfig])
  const workflowSteps = useMemo(() => {
    const unmatched = wf?.unmatchedThreeWayLines ?? ((s?.totalThreeWayLines || 0) - (s?.matchedThreeWayLines || 0))
    const openDisputes = wf?.openDisputesCount ?? s?.openDisputeCount ?? 0
    const pendingNetAndStmt = (wf?.pendingStatementsCount ?? d?.pendingStatements ?? 0) + (wf?.pendingNettingCount ?? 0)
    return [
      {
        id: 'b1', stepNo: 1, phase: 'input',
        title: 'Danh bạ Đối tác, TK 112 & Sàn TMĐT',
        subtitle: 'Chuẩn hóa đối tác 131/331, tài khoản NH 112, gian hàng Shopee/TikTok & 3PL COD.',
        role: 'Kế toán',
        count: wf ? `${wf.partnersCount} ĐT · ${wf.bankAccountsCount} NH` : (d?.partnerCount ?? '—'),
        to: '/partners'
      },
      {
        id: 'b2', stepNo: 2, phase: 'input',
        title: 'Nạp Sao kê Ngân hàng & File Sàn/COD',
        subtitle: 'Import sao kê NH 112, quyết toán sàn & đối soát COD (chống trùng SHA-256).',
        role: 'Kế toán',
        count: wf ? wf.importBatchesCount : '—',
        countLabel: 'lô nạp',
        to: '/imports'
      },
      {
        id: 'b3', stepNo: 3, phase: 'process',
        title: 'Khớp lệnh Tự động 3 Chiều & Dung sai',
        subtitle: 'Engine tự động khớp Bank 112 ↔ Sàn/COD ↔ Sổ cái 131 theo quy tắc dung sai.',
        role: 'Hệ thống',
        count: `${wf?.matchRatePct ?? s?.matchRatePct ?? 0}%`,
        countLabel: unmatched > 0 ? `(${unmatched} chưa khớp)` : 'khớp',
        pendingCount: unmatched > 0 ? unmatched : undefined,
        status: unmatched > 0 ? 'warn' : 'ok',
        to: '/three-way',
        passLabel: 'Cấn trừ Netting',
        passRoute: '/ar/netting',
        failLabel: 'Xử lý Tiền treo',
        failRoute: '/disputes'
      },
      {
        id: 'b4', stepNo: 4, phase: 'approve',
        title: 'Xử lý Ngoại lệ Tiền treo & Lệch phí',
        subtitle: 'Điều tra sai lệch tiền treo 3388, lệch phí vận chuyển/sàn & duyệt Write-Off.',
        role: 'Kế toán',
        count: openDisputes,
        countLabel: openDisputes > 0 ? 'ticket mở' : 'sạch lệch',
        pendingCount: openDisputes,
        status: openDisputes > 0 ? 'danger' : 'ok',
        to: '/disputes',
        passLabel: 'Bảng Đối soát',
        passRoute: '/statements',
        failLabel: 'Chỉnh Dung sai',
        failRoute: '/masters/rules'
      },
      {
        id: 'b5', stepNo: 5, phase: 'process',
        title: 'Cấn trừ Công nợ Netting & Cổng OTP',
        subtitle: 'Bù trừ 131 ↔ 331 cùng đối tác và gửi Portal OTP 6 số cho đối tác xác nhận.',
        role: 'Đối tác',
        count: pendingNetAndStmt,
        countLabel: 'phiếu chờ',
        pendingCount: pendingNetAndStmt > 0 ? pendingNetAndStmt : undefined,
        status: pendingNetAndStmt > 0 ? 'warn' : 'ok',
        to: '/ar/netting',
        passLabel: 'Dự phòng TT48',
        passRoute: '/aging',
        failLabel: 'Portal Đối tác OTP',
        failRoute: '/portal/PORTAL-GP-202601'
      },
      {
        id: 'b6', stepNo: 6, phase: 'finance',
        title: 'Trích lập Dự phòng Nợ TT48',
        subtitle: 'Tính tuổi nợ FIFO 5 nhóm quá hạn và dự phòng nợ khó đòi TK 2293 (0–100%).',
        role: 'Kế toán trưởng',
        count: wf?.overduePartnersCount ?? d?.overdueCount ?? 0,
        countLabel: 'ĐT quá hạn',
        pendingCount: (wf?.overduePartnersCount ?? d?.overdueCount ?? 0) > 0 ? (wf?.overduePartnersCount ?? d?.overdueCount) : undefined,
        status: (wf?.overduePartnersCount ?? d?.overdueCount ?? 0) > 0 ? 'warn' : 'ok',
        to: '/aging'
      },
      {
        id: 'b7', stepNo: 7, phase: 'done',
        title: 'Tuổi nợ AR/AP & Thác nước Quyết toán',
        subtitle: 'Giám sát DSO/CEI, rò rỉ phí sàn 7 lớp, cầu Bank 112 & báo cáo tổng hợp CFO.',
        role: 'Giám đốc TC',
        count: `${s?.matchedThreeWayLines ?? 0}/${s?.totalThreeWayLines ?? 0}`,
        countLabel: 'đã đối soát',
        status: 'ok',
        to: '/reports'
      }
    ]
  }, [wf, s, d])

  if (err) return <Flash msg={{ ok: false, text: err }} />
  if (!d) return <div className="card"><p className="muted">Đang tải dữ liệu điều hành...</p></div>

  return (
    <>
      <VinaWorkflowMap
        title="Luồng Đối soát 3 Chiều & Công nợ AR/AP 7 Bước (Bank 112 ↔ Sàn/COD ↔ ERP)"
        subtitle="Từ chuẩn hóa đối tác & nạp sao kê → khớp lệnh 3 chiều → xử lý tiền treo → Netting OTP → dự phòng TT48 → thác nước quyết toán CFO."
        steps={workflowSteps}
        activeStepId={(s?.openDisputeCount || 0) > 0 ? 'b4' : 'b3'}
        onSelectStep={(step) => {
          const target = step?.route || step?.to
          if (target) nav(target)
        }}
      />

      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tổng phải thu (AR)</span><span className="kpi-icon"><Icon name="brand" size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(d.totalReceivable)}</div>
          <div className="kpi-sub"><span>{d.partnerCount} đối tác công nợ</span><span className="badge primary">TK 131</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tỷ lệ khớp 3 chiều</span><span className="kpi-icon"><Icon name="threeway" size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--ok)' }}>{s ? `${s.matchRatePct}%` : '—'}</div>
          <div className="kpi-sub"><span>{s ? `${s.matchedThreeWayLines}/${s.totalThreeWayLines} chứng từ` : 'Bank ↔ Sàn ↔ ERP'}</span><span className="delta-up">3-Way Engine</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Đối tác quá hạn &amp; TT48</span><span className="kpi-icon"><Icon name="aging" size={16} /></span></div>
          <div className="kpi-val" style={{ color: d.overdueCount > 0 ? 'var(--err)' : 'var(--ok)' }}>{d.overdueCount}</div>
          <div className="kpi-sub"><span>Dự phòng: {fmtMoney(s?.tt48ProvisionTotal)}</span><span className="delta-warn">TT48/2019</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Tranh chấp &amp; Lệch mở</span><span className="kpi-icon"><Icon name="dispute" size={16} /></span></div>
          <div className="kpi-val" style={{ color: (s?.openDisputeCount || 0) > 0 ? 'var(--warn)' : 'var(--ok)' }}>{s?.openDisputeCount ?? d.pendingStatements}</div>
          <div className="kpi-sub"><span>Giá trị: {fmtMoney(s?.unresolvedDiscrepancyValue)}</span><span className="badge warning">SLA 48h</span></div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Phân tích tuổi nợ toàn hệ thống (FIFO)</h2>
              <div className="muted">Cấn trừ thanh toán từ hóa đơn cũ nhất · Nhấn chi tiết tại trang Tuổi nợ AR/AP</div>
            </div>
            <div className="row">
              <button type="button" className="btn ghost sm" onClick={() => nav('/aging')}>Tuổi nợ &amp; TT48</button>
              <button type="button" className="btn sm" onClick={onNewStatement}><Icon name="plus" size={14} /> Lập bảng đối soát</button>
            </div>
          </div>
          <AgingBars a={d.aging} />
          <div className="row" style={{ marginTop: 14, justifyContent: 'space-between', paddingTop: 10, borderTop: '1px solid #f1f5f9' }}>
            <div className="muted">Thao tác nhanh nghiệp vụ chuyên sâu:</div>
            <div className="row">
              <button type="button" className="btn ghost xs" onClick={() => nav('/three-way')}><Icon name="threeway" size={12} /> Bàn làm việc 3 Chiều</button>
              <button type="button" className="btn ghost xs" onClick={() => nav('/disputes')}><Icon name="dispute" size={12} /> Bảng Tranh chấp</button>
              <button type="button" className="btn ghost xs" onClick={() => nav('/reports')}><Icon name="bar" size={12} /> Báo cáo Recon BI</button>
            </div>
          </div>
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Top đối tác dư nợ cao</h2>
            <span className="muted">Nhấn vào dòng để mở sổ cái</span>
          </div>
          <div className="table-wrap">
            <table data-no-row-detail="true">
              <thead><tr><th>Đối tác</th><th className="right">Dư nợ</th><th className="right">Quá hạn</th></tr></thead>
              <tbody>
                {d.top.map((t, i) => (
                  <tr key={i} className="clickable" data-no-row-detail="true" onClick={() => t.id && onOpenPartner(t.id)}>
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

      <div className="card">
        <div className="card-header">
          <div>
            <h2 className="card-title">Bản đồ Sẵn sàng Đối soát &amp; Thác nước Tiền treo (3-Way Readiness)</h2>
            <div className="muted">Tình trạng khớp lệnh Bank 112 ↔ Sàn/COD ↔ Sổ cái 131/331, công nợ bù trừ và trích lập TT48/2019</div>
          </div>
          <button type="button" className="btn ghost sm" onClick={() => nav('/reports')}>Xem Waterfall BI →</button>
        </div>
        <div className="kpi-grid" style={{ marginBottom: 0 }}>
          <div className="kpi clickable" style={{ cursor: 'pointer' }} onClick={() => nav('/imports')}>
            <div className="kpi-top"><span className="kpi-label">Lô sao kê đã nhập</span><span className="badge primary">SHA-256</span></div>
            <div className="kpi-val">{wf?.importBatchesCount ?? 0}</div>
            <div className="kpi-sub"><span>{wf?.totalSourceLines ?? 0} dòng NH/Sàn/COD</span><span className="badge info">Nạp file →</span></div>
          </div>
          <div className="kpi clickable" style={{ cursor: 'pointer' }} onClick={() => nav('/three-way')}>
            <div className="kpi-top"><span className="kpi-label">Chưa khớp 3 bên</span><span className={`badge ${(wf?.unmatchedThreeWayLines || 0) > 0 ? 'warning' : 'success'}`}>3-Way</span></div>
            <div className="kpi-val">{wf?.unmatchedThreeWayLines ?? 0}</div>
            <div className="kpi-sub"><span>Tỷ lệ khớp {s?.matchRatePct ?? 0}%</span><span className="delta-up">Auto-Match →</span></div>
          </div>
          <div className="kpi clickable" style={{ cursor: 'pointer' }} onClick={() => nav('/disputes')}>
            <div className="kpi-top"><span className="kpi-label">Tiền treo &amp; chênh lệch đang mở</span><span className={`badge ${(s?.openDisputeCount || 0) > 0 ? 'danger' : 'success'}`}>SLA</span></div>
            <div className="kpi-val" style={{ color: (s?.openDisputeCount || 0) > 0 ? 'var(--err)' : 'var(--ok)' }}>{s?.openDisputeCount ?? 0}</div>
            <div className="kpi-sub"><span>Giá trị: {fmtMoney(s?.unresolvedDiscrepancyValue)}</span><span className="delta-warn">Xử lý →</span></div>
          </div>
          <div className="kpi clickable" style={{ cursor: 'pointer' }} onClick={() => nav('/ar/netting')}>
            <div className="kpi-top"><span className="kpi-label">Cấn trừ &amp; dự phòng</span><span className="badge warning">131↔331</span></div>
            <div className="kpi-val">{fmtMoney(s?.tt48ProvisionTotal)}</div>
            <div className="kpi-sub"><span>{wf?.pendingNettingCount ?? 0} lệnh Netting chờ duyệt</span><span className="badge primary">Cấn trừ →</span></div>
          </div>
        </div>
      </div>
    </>
  )
}

export function AgingPage({ refreshKey }) {
  const [tab, setTab] = useState('AR')
  const [q, setQ] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [data, setData] = useState(null)
  const [drill, setDrill] = useState(null)
  const [msg, setMsg] = useState(null)

  const load = async (p = page, ps = pageSize, t = tab, query = q) => {
    try {
      const r = await api.aging({ type: t, q: query, page: p, pageSize: ps })
      setData(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  useEffect(() => { load(page, pageSize, tab, q) }, [page, pageSize, tab, refreshKey])

  const openPartnerDrill = async (partnerId) => {
    try {
      const r = await api.partnerAging(partnerId)
      setDrill(r.data)
    } catch (e) { setMsg({ ok: false, text: e.message }) }
  }

  const paged = data?.paged || { items: [], page: 1, pageSize: 15, totalCount: 0, totalPages: 1 }
  const activeSum = tab === 'AP' ? data?.apSummary : data?.arSummary
  const agingConfig = useMemo(() => ({
    title: `Báo cáo Tuổi nợ ${tab === 'AP' ? 'Phải trả (AP — 331)' : 'Phải thu (AR — 131)'} & Dự phòng TT48`,
    fileNameBase: `MiniReconcile-TuoiNo-${tab}`,
    onExportExcel: () => api.exportAgingExcel(),
    onExportPdf: () => api.exportAgingPdf()
  }), [tab])
  useVinaPageExport(agingConfig, [agingConfig])

  return (
    <>
      <Flash msg={msg} />
      <div className="kpi-grid">
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Phải thu AR (TK 131)</span><span className="kpi-icon"><Icon name="aging" size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(data?.arSummary?.totalBalance)}</div>
          <div className="kpi-sub"><span>Quá hạn: {fmtMoney(data?.arSummary?.overdueTotal)}</span><span className="badge primary">FIFO</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Phải trả AP (TK 331)</span><span className="kpi-icon"><Icon name="users" size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--info)' }}>{fmtMoney(data?.apSummary?.totalBalance)}</div>
          <div className="kpi-sub"><span>Quá hạn: {fmtMoney(data?.apSummary?.overdueTotal)}</span><span className="badge info">NCC / NVC</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Nợ quá hạn &gt;90 ngày (AR)</span><span className="kpi-icon"><Icon name="dispute" size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--err)' }}>{fmtMoney(data?.arSummary?.over90)}</div>
          <div className="kpi-sub"><span>61–90N: {fmtMoney(data?.arSummary?.b61_90)}</span><span className="badge danger">Rủi ro cao</span></div>
        </div>
        <div className="kpi">
          <div className="kpi-top"><span className="kpi-label">Dự phòng TT48/2019 (TK 2293)</span><span className="kpi-icon"><Icon name="bar" size={16} /></span></div>
          <div className="kpi-val" style={{ color: 'var(--warn)' }}>{fmtMoney(data?.arSummary?.tt48ProvisionTotal)}</div>
          <div className="kpi-sub"><span>0% / 30% / 50% / 70% / 100%</span><span className="delta-warn">TT48/2019</span></div>
        </div>
      </div>

      <div className="charts-grid">
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Phân bổ Tuổi nợ {tab === 'AR' ? 'Phải thu (AR — 131)' : 'Phải trả (AP — 331)'}</h2>
              <div className="muted">Tính đến ngày {fmtDate(data?.asOf)} · 5 bậc (Trong hạn, 0–30, 31–60, 61–90, &gt;90 ngày)</div>
            </div>
          </div>
          {activeSum && <AgingBars a={activeSum} />}
        </div>

        <div className="card">
          <div className="card-header">
            <h2 className="card-title">Ước tính Trích lập Dự phòng Nợ khó đòi (TT 48/2019/TT-BTC)</h2>
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Mốc quá hạn TT48</th><th className="right">Tỷ lệ</th><th className="right">Giá trị nợ</th><th className="right">Trích lập (2293)</th></tr></thead>
              <tbody>
                {(data?.tt48Tiers || []).map(t => (
                  <tr key={t.tierCode}>
                    <td style={{ fontWeight: 600 }}>{t.label}</td>
                    <td className="right tnum"><Badge text={`${t.ratePct}%`} css={t.ratePct === 0 ? 'success' : t.ratePct >= 70 ? 'danger' : 'warning'} /></td>
                    <td className="right tnum">{fmtMoney(t.exposureAmount)}</td>
                    <td className="right tnum" style={{ fontWeight: 700, color: t.provisionAmount > 0 ? 'var(--err)' : 'var(--muted)' }}>{fmtMoney(t.provisionAmount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <div>
            <h1 className="card-title">Bảng Chi tiết Tuổi nợ AR / AP &amp; Drill-down từng Đối tác</h1>
            <div className="muted">Nhấn vào bất kỳ đối tác để mở sổ chứng từ quá hạn &amp; dự phòng chi tiết từng hóa đơn</div>
          </div>
        </div>

        <div className="row" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
          <div className="tabs" style={{ marginBottom: 0 }}>
            <button type="button" className={`tab-btn ${tab === 'AR' ? 'active' : ''}`} onClick={() => { setTab('AR'); setPage(1) }}>Công nợ Phải thu (AR — 131)</button>
            <button type="button" className={`tab-btn ${tab === 'AP' ? 'active' : ''}`} onClick={() => { setTab('AP'); setPage(1) }}>Công nợ Phải trả (AP — 331)</button>
          </div>
          <div className="row">
            <input style={{ width: 230 }} placeholder="Tìm mã hoặc tên đối tác..." value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && (setPage(1), load(1, pageSize, tab, q))} />
            <button type="button" className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize, tab, q) }}><Icon name="search" size={14} /> Lọc</button>
          </div>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã ĐT</th><th>Tên đối tác</th><th>Phân loại</th>
                <th className="right">Tổng số dư</th><th className="right">Trong hạn</th>
                <th className="right">0–30N</th><th className="right">31–60N</th>
                <th className="right">61–90N</th><th className="right">&gt;90N</th>
                {tab === 'AR' && <th className="right">TT48 (2293)</th>}
              </tr>
            </thead>
            <tbody>
              {paged.items.map(r => (
                <tr key={r.partnerId} className="clickable" onClick={() => openPartnerDrill(r.partnerId)}>
                  <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{r.code}</td>
                  <td className="cell-ellipsis" style={{ fontWeight: 600 }}>{r.name}</td>
                  <td><Badge text={r.partnerType} css="secondary" /></td>
                  <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(r.totalBalance)}</td>
                  <td className="right tnum">{fmtMoney(r.current)}</td>
                  <td className="right tnum">{fmtMoney(r.b0_30)}</td>
                  <td className="right tnum" style={{ color: r.b31_60 > 0 ? 'var(--warn)' : undefined }}>{fmtMoney(r.b31_60)}</td>
                  <td className="right tnum" style={{ color: r.b61_90 > 0 ? 'var(--warn)' : undefined }}>{fmtMoney(r.b61_90)}</td>
                  <td className="right tnum" style={{ color: r.over90 > 0 ? 'var(--err)' : undefined, fontWeight: r.over90 > 0 ? 700 : 400 }}>{fmtMoney(r.over90)}</td>
                  {tab === 'AR' && <td className="right tnum" style={{ fontWeight: 700, color: r.tt48Provision > 0 ? 'var(--err)' : 'var(--muted)' }}>{fmtMoney(r.tt48Provision)}</td>}
                </tr>
              ))}
              {paged.items.length === 0 && <tr><td colSpan={tab === 'AR' ? 10 : 9} className="muted center" style={{ padding: 24 }}>Không có dữ liệu công nợ phù hợp.</td></tr>}
            </tbody>
          </table>
        </div>
        <Pager page={paged.page} pageSize={pageSize} totalCount={paged.totalCount} totalPages={paged.totalPages}
          onPage={setPage} onPageSize={ps => { setPageSize(ps); setPage(1) }} />
      </div>

      {drill && (
        <Drawer
          title={`Chi tiết Tuổi nợ: ${drill.name}`}
          subtitle={`Mã ${drill.code} · Phân loại: ${drill.partnerType} · Hướng: ${drill.direction}`}
          badge={<Badge text={drill.tt48ProvisionTotal > 0 ? `Dự phòng ${fmtMoney(drill.tt48ProvisionTotal)}` : 'An toàn'} css={drill.tt48ProvisionTotal > 0 ? 'warning' : 'success'} />}
          onClose={() => setDrill(null)}
          footer={
            <>
              <div className="row">
                <button type="button" className="btn ghost sm" onClick={() => api.exportPdf({ partnerId: drill.partnerId })}><Icon name="printer" size={14} /> In Biên bản Đối tác (PDF)</button>
                <button type="button" className="btn ghost sm" onClick={() => api.exportAgingExcel()}><Icon name="file" size={14} /> Xuất Excel</button>
              </div>
              <button type="button" className="btn sm" onClick={() => setDrill(null)}>Đóng</button>
            </>
          }
        >
          <div className="dl">
            <div className="dl-item"><span className="k">Phải thu AR mở</span><span className="v tnum" style={{ color: 'var(--brand)' }}>{fmtMoney(drill.arBalance)}</span></div>
            <div className="dl-item"><span className="k">Phải trả AP mở</span><span className="v tnum" style={{ color: 'var(--info)' }}>{fmtMoney(drill.apBalance)}</span></div>
            <div className="dl-item"><span className="k">Dự phòng TT48 (2293)</span><span className="v tnum" style={{ color: 'var(--err)' }}>{fmtMoney(drill.tt48ProvisionTotal)}</span></div>
          </div>

          <div className="section-h"><span>Chứng từ Phải thu AR chưa tất toán ({drill.arOpenItems.length})</span></div>
          <div className="table-wrap" style={{ marginBottom: 14 }}>
            <table>
              <thead><tr><th>Chứng từ</th><th>Ngày CT</th><th>Hạn TT</th><th className="right">Còn lại</th><th className="right">Quá hạn</th><th className="right">TT48</th></tr></thead>
              <tbody>
                {drill.arOpenItems.map((it, idx) => (
                  <tr key={idx}>
                    <td className="mono" style={{ fontWeight: 600 }}>{it.docNo}</td>
                    <td>{fmtDate(it.entryDate)}</td>
                    <td>{fmtDate(it.dueDate)}</td>
                    <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(it.remainingAmount)}</td>
                    <td className="right tnum"><Badge text={it.daysOverdue > 0 ? `${it.daysOverdue}N` : 'Trong hạn'} css={it.daysOverdue > 90 ? 'danger' : it.daysOverdue > 0 ? 'warning' : 'success'} /></td>
                    <td className="right tnum">{it.tt48RatePct}% ({fmtMoney(it.tt48Provision)})</td>
                  </tr>
                ))}
                {drill.arOpenItems.length === 0 && <tr><td colSpan={6} className="muted center" style={{ padding: 16 }}>Không còn dư nợ AR mở.</td></tr>}
              </tbody>
            </table>
          </div>

          {drill.apOpenItems.length > 0 && (
            <>
              <div className="section-h"><span>Chứng từ Phải trả AP chưa tất toán ({drill.apOpenItems.length})</span></div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Chứng từ</th><th>Ngày CT</th><th>Hạn TT</th><th className="right">Còn lại</th><th className="right">Nhóm tuổi nợ</th></tr></thead>
                  <tbody>
                    {drill.apOpenItems.map((it, idx) => (
                      <tr key={idx}>
                        <td className="mono" style={{ fontWeight: 600 }}>{it.docNo}</td>
                        <td>{fmtDate(it.entryDate)}</td>
                        <td>{fmtDate(it.dueDate)}</td>
                        <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(it.remainingAmount)}</td>
                        <td className="right">{it.bucket} ({it.daysOverdue}N)</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </>
          )}
        </Drawer>
      )}
    </>
  )
}
