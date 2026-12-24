import React, { useMemo } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fmtDate, fmtMoney } from '../api'
import { Part, useSources } from '../components/DashPart'
import { VinaWorkflowMap } from '../vinacore-ui/components/VinaWorkflowMap'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'
import { VinaScene } from '../scene/VinaScene'

const data = (p) => p.then(r => r.data)
const SOURCES = { d: () => data(api.dashboard()), bi: () => data(api.reconBi()), wf: () => data(api.workflowSummary()), three: () => data(api.threeWay()) }
const short = (v) => {
  const a = Math.abs(v); const [n, u] = a >= 1e9 ? [v / 1e9, 'tỷ'] : a >= 1e6 ? [v / 1e6, 'triệu'] : [v, 'đ']
  return `${n.toLocaleString('vi-VN', { maximumFractionDigits: a >= 1e9 ? 2 : a >= 1e6 ? 1 : 0 })} ${u}`
}
const LEFT = ['#0f6c9c', '#1b8f86', '#3b5b9a', '#5c7f2f']
const RIGHT = ['#c8581e', '#8c2f56', '#c08a1e', '#6b4a8f']
const AGES = [['current', 'Trong hạn', '#027a6b'], ['b1_30', 'Quá 1–30 ngày', '#c9a13b'], ['b31_60', 'Quá 31–60 ngày', '#c67a2c'], ['b61_90', 'Quá 61–90 ngày', '#a84a26'], ['over90', 'Quá trên 90 ngày', '#6f2424']]
const top4 = (map, colors, to) => {
  const all = Object.entries(map).filter(([, v]) => v > 0).sort((a, b) => b[1] - a[1])
  const list = all.length > 4 ? [...all.slice(0, 3), ['Khác', all.slice(3).reduce((s, [, v]) => s + v, 0)]] : all
  return list.map(([label, value], i) => ({ label, value, short: short(value), color: colors[i], to }))
}

export function Dashboard({ refreshKey, onOpenPartner, onNewStatement }) {
  const nav = useNavigate()
  const [of, part] = useSources(SOURCES, refreshKey)
  const d = of('d'); const bi = of('bi'); const wf = of('wf'); const three = of('three'); const s = bi?.summary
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

  const left = useMemo(() => {
    const byBank = {}
    for (const l of three?.bankLines || []) if (l.txDirection === 0) byBank[l.bankCode] = (byBank[l.bankCode] || 0) + l.amount
    return top4(byBank, LEFT, '/three-way')
  }, [three])
  const right = useMemo(() => top4(Object.fromEntries((bi?.sourceBreakdown || []).filter(x => !/ngân hàng|sổ cái/i.test(x.source)).map(x => [x.source, x.totalValue])), RIGHT, '/three-way'), [bi])
  const scene = useMemo(() => ({ left, right }), [left, right])
  const objects = [...left, ...right]
  const [bank, shop] = [left, right].map(l => l.reduce((n, x) => n + x.value, 0))
  const gap = bank - shop
  const jobs = [
    [wf?.unmatchedThreeWayLines, 'dòng chưa khớp', '/three-way'],
    [wf?.openDisputesCount, 'tranh chấp đang mở', '/disputes'],
    [wf?.pendingStatementsCount, 'bảng đối soát chờ xác nhận', '/statements'],
    [wf?.pendingNettingCount, 'phiếu cấn trừ chờ duyệt', '/ar/netting']
  ]
  const loose = (three?.bankLines || []).filter(l => l.matchStatus === 0).sort((a, b) => b.amount - a.amount).slice(0, 6)

  return (
    <div className="cn" data-dash="san-khau">
      <section className="cn-stage">
        <div className="cn-hero">
          <h2>Chênh lệch chưa khớp</h2>
          <Part {...part('bi')} height={84}><p className="cn-number">{fmtMoney(s?.unresolvedDiscrepancyValue)}</p></Part>
        </div>
        <div className="cn-wing l"><p>Ngân hàng báo có</p><Part {...part('three')} height={38}><p className="cn-figure" style={{ color: '#0f5f89' }}>{short(bank)}</p></Part></div>
        <VinaScene className="cn-scene" label="Cân tiền ngân hàng với tiền sàn báo" load={() => import('../scene/scales.js')} data={scene}
          items={objects.map(x => ({ label: x.label, note: fmtMoney(x.value) }))} onPick={i => objects[i] && nav(objects[i].to)} />
        <div className="cn-wing r"><p>Sàn và vận chuyển báo</p><Part {...part('bi')} height={38}><p className="cn-figure" style={{ color: '#a34614' }}>{short(shop)}</p></Part></div>
        {three && bi && <p className="cn-verdict">{gap === 0 ? 'Hai bên bằng nhau.' : `${gap > 0 ? 'Ngân hàng' : 'Sàn và vận chuyển'} nhiều hơn ${fmtMoney(Math.abs(gap))}. Đã khớp ${s.matchedThreeWayLines} trên ${s.totalThreeWayLines} dòng.`}</p>}
      </section>

      <div className="cn-body">
        <section>
          <Part {...part('wf')} height={124}>
            <ul className="cn-jobs">{jobs.map(([n, label, to]) => <li key={label}><Link to={to}><strong>{n}</strong><span>{label}</span></Link></li>)}</ul>
          </Part>
        </section>

        <section>
          <header className="cn-head"><h3>Tuổi nợ phải thu</h3><Link className="dash-link" to="/aging">Mở tuổi nợ</Link></header>
          <Part {...part('d')} height={110}>
            <div className="cn-ribbon" aria-hidden="true">{AGES.map(([k, name, c]) => d?.aging?.[k] > 0 && <i key={k} title={`${name}: ${fmtMoney(d.aging[k])}`} style={{ flexGrow: d.aging[k], background: c }} />)}</div>
            <dl className="cn-ages">{AGES.map(([k, name, c]) => <div key={k}><dt><i style={{ background: c }} />{name}</dt><dd>{short(d?.aging?.[k] || 0)}</dd></div>)}</dl>
          </Part>
        </section>

        <section className="cn-pair">
          <div>
            <header className="cn-head"><h3>Tiền về chưa rõ của ai</h3><Link className="dash-link" to="/three-way">Khớp lệnh</Link></header>
            <Part {...part('three')} height={380}>
              {loose.length === 0 && <p>Mọi dòng sao kê đều đã khớp.</p>}
              <ul className="cn-list">{loose.map(l => <li key={l.id}><button type="button" onClick={() => nav('/three-way')}><span>{l.partnerName || l.bankRefNo}</span><b>{fmtMoney(l.amount)}</b><small>{l.description}</small><small>{`${l.bankCode}, ${fmtDate(l.transactionDate)}`}</small></button></li>)}</ul>
            </Part>
          </div>
          <div>
            <header className="cn-head"><h3>Nợ nhiều nhất</h3><button type="button" className="dash-link" onClick={onNewStatement}>Lập bảng đối soát</button></header>
            <Part {...part('d')} height={380}>
              {d?.top?.length === 0 && <p>Chưa có đối tác nào còn nợ.</p>}
              <ul className="cn-list">{(d?.top || []).map(t => <li key={t.id}><button type="button" onClick={() => onOpenPartner(t.id)}><span>{t.partner}</span><b>{fmtMoney(t.balance)}</b><small /><small className={t.overdue > 0 ? 'late' : ''}>{t.overdue > 0 ? `quá hạn ${short(t.overdue)}` : 'trong hạn'}</small></button></li>)}</ul>
            </Part>
          </div>
        </section>

        <VinaWorkflowMap
          title="Quy trình đối soát"
          steps={workflowSteps}
          activeStepId={(s?.openDisputeCount || 0) > 0 ? 'b4' : 'b3'}
          onSelectStep={(step) => {
            const target = step?.route || step?.to
            if (target) nav(target)
          }}
        />
      </div>
    </div>
  )
}
