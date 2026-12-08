import React, { useEffect, useMemo, useState } from 'react'
import { Routes, Route, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api } from './api'
import { Flash, Icon } from './components/Ui'
import { VinaCopilotDrawer } from './vinacore-ui/components/VinaCopilotDrawer'
import { VinaConsentCheckbox, submitVinaConsent, validateVinaConsentState } from './vinacore-ui/components/VinaConsentCheckbox'
import { Dashboard, AgingPage } from './pages/DashboardAging'
import { ThreeWayPage, DisputesPage } from './pages/ThreeWayDisputes'
import { PartnersPage, PartnerDrawer, PartnerFormModal, StatementsPage, StatementDrawer, StatementForm } from './pages/PartnersStatements'
import { ReconBiPage, ToleranceRulesPage, OrgsPage } from './pages/BiMasters'
import { ImportBatchesPage, NettingBatchesPage, PortalConfirmPage, ChannelsLogisticsMasterPage, TermsReasonsPeriodsAuditPage } from './pages/Wave23EnterprisePages'

const MODULES = [
  {
    key: 'intake', label: '1. Danh bạ & Nạp Sao kê', icon: 'file', path: '/',
    match: (p) => p === '/' || p.startsWith('/partners') || p.startsWith('/masters/channels') || p.startsWith('/imports'),
    subs: [
      { to: '/', label: 'Điều hành & Luồng 7 Bước', icon: 'dash', end: true, group: '1. Đầu vào & Danh bạ (B1–B2)' },
      { to: '/partners', label: 'Đối tác Công nợ & Sổ cái', icon: 'users', group: '1. Đầu vào & Danh bạ (B1–B2)' },
      { to: '/masters/channels', label: 'Ngân hàng 112 / Sàn / COD', icon: 'bar', group: '1. Đầu vào & Danh bạ (B1–B2)' },
      { to: '/imports', label: 'Import Sao kê (SHA-256)', icon: 'file', group: '1. Đầu vào & Danh bạ (B1–B2)' }
    ]
  },
  {
    key: 'threeway', label: '2. Khớp 3 Chiều & Ngoại lệ', icon: 'threeway', path: '/three-way',
    match: (p) => p.startsWith('/three-way') || p.startsWith('/disputes') || p.startsWith('/masters/rules'),
    subs: [
      { to: '/three-way', label: 'Bàn làm việc 3 Chiều', icon: 'threeway', group: '2. Khớp lệnh & Ngoại lệ (B3–B4)' },
      { to: '/masters/rules', label: 'Ngưỡng dung sai (Rules)', icon: 'sliders', group: '2. Khớp lệnh & Ngoại lệ (B3–B4)' },
      { to: '/disputes', label: 'Xử lý Tiền treo & Lệch phí', icon: 'dispute', group: '2. Khớp lệnh & Ngoại lệ (B3–B4)' }
    ]
  },
  {
    key: 'netting', label: '3. Netting, Portal & TT48', icon: 'aging', path: '/ar/netting',
    match: (p) => p.toLowerCase().startsWith('/aging') || p.startsWith('/statements') || p.startsWith('/ar/') || p.startsWith('/portal'),
    subs: [
      { to: '/statements', label: 'Bảng đối soát định kỳ', icon: 'doc', group: '3. Cấn trừ & Dự phòng (B5–B6)' },
      { to: '/ar/netting', label: 'Bù trừ Công nợ 131↔331', icon: 'sliders', group: '3. Cấn trừ & Dự phòng (B5–B6)' },
      { to: '/portal/PORTAL-GP-202601', label: 'Portal Đối tác OTP', icon: 'doc', group: '3. Cấn trừ & Dự phòng (B5–B6)' },
      { to: '/aging', label: 'Tuổi nợ AR/AP & TT48', icon: 'aging', group: '3. Cấn trừ & Dự phòng (B5–B6)' }
    ]
  },
  {
    key: 'bi', label: '4. Thác nước & Quản trị', icon: 'bar', path: '/reports',
    match: (p) => p.startsWith('/reports') || p.startsWith('/masters/periods') || p.startsWith('/masters/orgs') || p === '/Org',
    subs: [
      { to: '/reports', label: 'DSO / Waterfall / Recon BI', icon: 'bar', group: '4. Quyết toán & Kiểm soát (B7)' },
      { to: '/masters/periods', label: 'Kỳ Khóa sổ, Điều khoản & Audit', icon: 'doc', group: '4. Quyết toán & Kiểm soát (B7)' },
      { to: '/masters/orgs', label: 'Tổ chức / Multi-Tenant', icon: 'org', group: '4. Quyết toán & Kiểm soát (B7)' }
    ]
  }
]

const ALL_SUBS = MODULES.flatMap(m => m.subs)

function Layout({ orgState, onTrigger, flash, onOpenConsent }) {
  const loc = useLocation()
  const nav = useNavigate()
  const [collapsed, setCollapsed] = useState(false)
  const [mobileNavOpen, setMobileNavOpen] = useState(false)
  const [subFilter, setSubFilter] = useState('')
  const [cmdOpen, setCmdOpen] = useState(false)
  const [cmdQ, setCmdQ] = useState('')

  useEffect(() => {
    setMobileNavOpen(false)
  }, [loc.pathname])

  const activeMod = useMemo(() => MODULES.find(m => m.match(loc.pathname)) || MODULES[0], [loc.pathname])
  const activeSub = useMemo(() => ALL_SUBS.find(s => loc.pathname.toLowerCase() === s.to.toLowerCase()) || activeMod.subs[0], [activeMod, loc.pathname])

  useEffect(() => {
    const h = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); setCmdOpen(v => !v); setCmdQ('') }
      else if (e.key === 'Escape') setCmdOpen(false)
    }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [])

  const cmdItems = useMemo(() => {
    const all = [
      { label: 'Bảng điều khiển công nợ', cat: 'Điều hành', to: '/' },
      { label: 'Báo cáo DSO, Waterfall & Recon BI', cat: 'Điều hành', to: '/reports' },
      { label: 'Bàn làm việc Đối soát 3 Chiều', cat: 'Đối soát', to: '/three-way' },
      { label: 'Lịch sử Import Sao kê Đa nguồn', cat: 'Đối soát', to: '/imports' },
      { label: 'Tranh chấp & Phê duyệt Write-Off', cat: 'Ngoại lệ', to: '/disputes' },
      { label: 'Phân tích Tuổi nợ AR/AP & TT48', cat: 'Công nợ', to: '/aging' },
      { label: 'Danh bạ Đối tác & Sổ cái', cat: 'Master', to: '/partners' },
      { label: 'Bảng đối soát định kỳ', cat: 'Công nợ', to: '/statements' },
      { label: 'Bù trừ Công nợ 131 ↔ 331 (Netting)', cat: 'Công nợ', to: '/ar/netting' },
      { label: 'Portal Đối tác Xác nhận OTP', cat: 'Portal', to: '/portal/PORTAL-GP-202601' },
      { label: 'Ngân hàng 112, Sàn TMĐT & NVC COD', cat: 'Master', to: '/masters/channels' },
      { label: 'Quy tắc Ngưỡng dung sai (Dry-Run)', cat: 'Master', to: '/masters/rules' },
      { label: 'Kỳ Khóa sổ, Điều khoản TT & Audit Log', cat: 'Quản trị', to: '/masters/periods' },
      { label: 'Quản trị Tổ chức & Tenant', cat: 'Master', to: '/masters/orgs' }
    ]
    const k = cmdQ.trim().toLowerCase()
    return k ? all.filter(x => x.label.toLowerCase().includes(k) || x.cat.toLowerCase().includes(k)) : all
  }, [cmdQ])

  const filteredSubs = ALL_SUBS.filter(s => !subFilter.trim() || s.label.toLowerCase().includes(subFilter.trim().toLowerCase()))

  const handleOrgSwitch = async (id) => {
    await api.switchOrg(id)
    window.location.reload()
  }

  return (
    <div className="vc-shell">
      <header className="vc-topbar">
        <button
          type="button"
          className="vc-hamburger-btn rec-hamburger-btn"
          aria-label="Mở menu điều hướng"
          onClick={() => setMobileNavOpen(v => !v)}
        >
          ☰
        </button>
        <div className="vc-brand" onClick={() => { nav('/'); setMobileNavOpen(false) }}>
          <div className="vc-brand-mark"><Icon name="brand" size={18} /></div>
          <div>
            <div className="vc-brand-name">MiniReconcile</div>
            <div className="vc-brand-sub">3-Way Recon · AR/AP · TT48</div>
          </div>
        </div>

        <nav className="vc-top-tabs" aria-label="Phân hệ chính">
          {MODULES.map(m => (
            <button key={m.key} type="button"
              className={`vc-top-tab ${activeMod.key === m.key ? 'active' : ''}`}
              onClick={() => nav(m.path)}>
              <Icon name={m.icon} size={15} />
              <span>{m.label}</span>
            </button>
          ))}
        </nav>

        <div className="vc-top-right">
          {orgState.items?.length > 0 && (
            <select aria-label="Chuyển tổ chức" className="vc-org-select" value={orgState.currentOrgId || ''} onChange={e => handleOrgSwitch(e.target.value)}>
              {orgState.items.map(o => <option key={o.id} value={o.id}>{o.name}</option>)}
            </select>
          )}
          <button type="button" className="vc-top-btn" onClick={() => api.exportExcel().catch(e => alert(e.message))}>
            <Icon name="file" size={13} /> <span>Xuất Excel (.xlsx)</span>
          </button>
          <button type="button" className="vc-top-btn" onClick={() => api.exportPdf().catch(e => alert(e.message))}>
            <Icon name="printer" size={13} /> <span>In / Tải PDF</span>
          </button>
          <button type="button" className="vc-top-btn" onClick={() => { setCmdOpen(true); setCmdQ('') }}>
            <Icon name="search" size={13} /> <span className="vc-kbd">Ctrl+K</span>
          </button>
        </div>
      </header>

      {mobileNavOpen ? (
        <div className="vc-mobile-backdrop" onClick={() => setMobileNavOpen(false)} />
      ) : null}

      <div className="vc-body">
        <aside className={`vc-sidebar ${collapsed ? 'collapsed' : ''} ${mobileNavOpen ? 'mobile-open' : ''}`}>
          <div className="vc-sidebar-head">
            <span className="vc-sidebar-title">Nghiệp vụ &amp; Master</span>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <button type="button" className="vc-collapse-btn" onClick={() => setCollapsed(v => !v)} aria-label="Thu gọn menu"><Icon name="menu" size={15} /></button>
              <button
                type="button"
                className="vc-sidebar-close rec-mobile-close"
                aria-label="Đóng menu"
                onClick={() => setMobileNavOpen(false)}
              >
                ✕
              </button>
            </div>
          </div>
          <div className="vc-sidebar-search"><input placeholder="Lọc chức năng / Master..." value={subFilter} onChange={e => setSubFilter(e.target.value)} /></div>
          <nav className="vc-subnav" aria-label="Menu chức năng">
            {filteredSubs.map((s, idx) => {
              const showGroup = idx === 0 || filteredSubs[idx - 1].group !== s.group
              return (
                <React.Fragment key={s.to}>
                  {showGroup && <div className="vc-nav-group">{s.group}</div>}
                  <NavLink to={s.to} end={s.end} className={({ isActive }) => `vc-sublink ${isActive ? 'active' : ''}`}>
                    <Icon name={s.icon} size={15} /><span>{s.label}</span>
                  </NavLink>
                </React.Fragment>
              )
            })}
          </nav>
          <div className="vc-sidebar-foot">
            <button
              type="button"
              className="btn xs ghost"
              onClick={() => { onOpenConsent(); setMobileNavOpen(false) }}
            >
              NĐ 13/2023
            </button>
            <span className="badge primary">TT48 · PRO</span>
          </div>
        </aside>

        <main className="vc-main">
          <div className="vc-subbar">
            <div className="breadcrumb"><span>{activeMod.label}</span><span>/</span><strong>{activeSub?.label}</strong></div>
            <div className="row">
              <button type="button" className="btn ghost sm" onClick={() => api.exportExcel().catch(e => alert(e.message))}><Icon name="file" size={14} /> Xuất Excel (.xlsx)</button>
              <button type="button" className="btn ghost sm" onClick={() => api.exportPdf().catch(e => alert(e.message))}><Icon name="printer" size={14} /> In / Tải PDF</button>
              <button type="button" className="btn ghost sm" onClick={() => onTrigger('newPartner')}>+ Thêm đối tác</button>
              <button type="button" className="btn sm" onClick={() => onTrigger('newStatement')}><Icon name="plus" size={14} /> Lập bảng đối soát</button>
            </div>
          </div>
          <div className="content-body">
            <Flash msg={flash} />
            <Outlet />
          </div>
        </main>
      </div>

      {cmdOpen && (
        <div className="modal-bg" onClick={() => setCmdOpen(false)}>
          <div className="modal cmd-modal" onClick={e => e.stopPropagation()}>
            <input className="cmd-input" autoFocus placeholder="Tìm nhanh màn hình..." value={cmdQ} onChange={e => setCmdQ(e.target.value)} />
            <div className="cmd-list">
              {cmdItems.map((c, i) => (
                <button key={i} type="button" className="cmd-item" onClick={() => { nav(c.to); setCmdOpen(false); setCmdQ('') }}>
                  <span>{c.label}</span><span className="badge secondary">{c.cat}</span>
                </button>
              ))}
              {cmdItems.length === 0 && <div className="muted" style={{ padding: 14 }}>Không có kết quả.</div>}
            </div>
          </div>
        </div>
      )}
    </div>
  )
}

export default function App() {
  const [orgState, setOrgState] = useState({ currentOrgId: '', items: [] })
  const [openPartnerId, setOpenPartnerId] = useState(null)
  const [openStmtId, setOpenStmtId] = useState(null)
  const [showPartnerForm, setShowPartnerForm] = useState(false)
  const [stmtPartnerInit, setStmtPartnerInit] = useState(null)
  const [showStmtForm, setShowStmtForm] = useState(false)
  const [refreshKey, setRefreshKey] = useState(0)
  const [flash, setFlash] = useState(null)
  const [showConsent, setShowConsent] = useState(false)
  const [consentState, setConsentState] = useState({
    consentProfileAndLogin: false,
    consentPreferencesAndAiHistory: true
  })
  const [consentErr, setConsentErr] = useState('')
  const [consentDone, setConsentDone] = useState('')
  const [consentBusy, setConsentBusy] = useState(false)

  const handleSaveConsent = async (e) => {
    e.preventDefault()
    const check = validateVinaConsentState(consentState.consentProfileAndLogin)
    if (!check.valid) {
      setConsentErr(check.message)
      return
    }
    setConsentBusy(true)
    setConsentErr('')
    try {
      await submitVinaConsent('', {
        userId: 'recon_specialist',
        email: 'doisoat@minireconcile.vn',
        fullName: 'Kế toán Công nợ & Đối soát 3PL',
        phone: '0904848202',
        role: 'ArApAccountant',
        systemCode: 'MiniReconcile',
        consentProfileAndLogin: consentState.consentProfileAndLogin,
        consentPreferencesAndAiHistory: consentState.consentPreferencesAndAiHistory
      })
      setConsentDone('Đã lưu đồng thuận NĐ 13/2023/NĐ-CP vào hệ thống kiểm toán.')
    } catch (ex) {
      setConsentErr(ex?.message || 'Không thể lưu đồng thuận.')
    } finally {
      setConsentBusy(false)
    }
  }

  const reloadOrgs = () => api.orgs().then(r => setOrgState(r.data)).catch(() => {})
  useEffect(() => { reloadOrgs() }, [])

  const notify = (text) => { setFlash({ ok: true, text }); setRefreshKey(k => k + 1); setTimeout(() => setFlash(null), 4000) }
  const bump = () => setRefreshKey(k => k + 1)
  const trigger = (action) => {
    if (action === 'newPartner') setShowPartnerForm(true)
    if (action === 'newStatement') { setStmtPartnerInit(null); setShowStmtForm(true) }
  }

  return (
    <>
      <Routes>
        <Route path="/" element={<Layout orgState={orgState} onTrigger={trigger} flash={flash} onOpenConsent={() => { setConsentErr(''); setConsentDone(''); setShowConsent(true) }} />}>
          <Route index element={<Dashboard refreshKey={refreshKey} onOpenPartner={setOpenPartnerId} onNewStatement={() => trigger('newStatement')} />} />
          <Route path="aging" element={<AgingPage refreshKey={refreshKey} />} />
          <Route path="Aging" element={<AgingPage refreshKey={refreshKey} />} />
          <Route path="three-way" element={<ThreeWayPage refreshKey={refreshKey} />} />
          <Route path="imports" element={<ImportBatchesPage refreshKey={refreshKey} />} />
          <Route path="disputes" element={<DisputesPage refreshKey={refreshKey} />} />
          <Route path="partners" element={<PartnersPage refreshKey={refreshKey} onOpenPartner={setOpenPartnerId} onChanged={bump} />} />
          <Route path="masters/partners" element={<PartnersPage refreshKey={refreshKey} onOpenPartner={setOpenPartnerId} onChanged={bump} />} />
          <Route path="statements" element={<StatementsPage refreshKey={refreshKey} onOpenStatement={setOpenStmtId} onNewStatement={() => trigger('newStatement')} onChanged={bump} />} />
          <Route path="ar/netting" element={<NettingBatchesPage refreshKey={refreshKey} />} />
          <Route path="portal" element={<PortalConfirmPage />} />
          <Route path="portal/:token" element={<PortalConfirmPage />} />
          <Route path="reports" element={<ReconBiPage refreshKey={refreshKey} />} />
          <Route path="masters/channels" element={<ChannelsLogisticsMasterPage refreshKey={refreshKey} />} />
          <Route path="masters/rules" element={<ToleranceRulesPage />} />
          <Route path="masters/periods" element={<TermsReasonsPeriodsAuditPage refreshKey={refreshKey} />} />
          <Route path="masters/orgs" element={<OrgsPage onSwitched={() => { reloadOrgs(); bump() }} />} />
          <Route path="Org" element={<OrgsPage onSwitched={() => { reloadOrgs(); bump() }} />} />
          <Route path="*" element={<Dashboard refreshKey={refreshKey} onOpenPartner={setOpenPartnerId} onNewStatement={() => trigger('newStatement')} />} />
        </Route>
      </Routes>

      {openPartnerId && <PartnerDrawer id={openPartnerId} onClose={() => setOpenPartnerId(null)} onChanged={bump} onOpenCreateStatement={pid => { setOpenPartnerId(null); setStmtPartnerInit(pid); setShowStmtForm(true) }} />}
      {openStmtId && <StatementDrawer id={openStmtId} onClose={() => setOpenStmtId(null)} onChanged={bump} />}
      {showPartnerForm && <PartnerFormModal onClose={() => setShowPartnerForm(false)} onSaved={m => { setShowPartnerForm(false); notify(m) }} />}
      {showStmtForm && <StatementForm initialPartnerId={stmtPartnerInit} onClose={() => setShowStmtForm(false)} onSaved={m => { setShowStmtForm(false); notify(m) }} />}

      {showConsent ? (
        <div className="vc-modal-backdrop" role="dialog" aria-modal="true" aria-label="Đồng thuận Dữ liệu Cá nhân NĐ 13/2023" onClick={() => setShowConsent(false)}>
          <div className="vc-modal" onClick={e => e.stopPropagation()}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
              <h3 style={{ margin: 0, fontSize: 17, color: '#0f172a' }}>
                Quyền riêng tư &amp; Đồng thuận NĐ 13/2023/NĐ-CP
              </h3>
              <button type="button" className="btn xs ghost" onClick={() => setShowConsent(false)}>Đóng</button>
            </div>
            <p className="muted" style={{ marginTop: 0 }}>
              Quản lý đồng thuận lưu trữ thông tin chuyên viên đối soát công nợ và lịch sử hội thoại ReconcileCopilot.
            </p>
            <form onSubmit={handleSaveConsent}>
              <VinaConsentCheckbox
                consentProfileAndLogin={consentState.consentProfileAndLogin}
                consentPreferencesAndAiHistory={consentState.consentPreferencesAndAiHistory}
                onChange={setConsentState}
                showError={Boolean(consentErr)}
              />
              {consentErr ? <div className="flash err" style={{ marginTop: 10 }}>{consentErr}</div> : null}
              {consentDone ? <div className="flash ok" style={{ marginTop: 10 }}>{consentDone}</div> : null}
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 14 }}>
                <button type="button" className="btn ghost" onClick={() => setShowConsent(false)}>Đóng</button>
                <button type="submit" className="btn" disabled={consentBusy || !consentState.consentProfileAndLogin}>
                  {consentBusy ? 'Đang lưu...' : 'Xác nhận Đồng thuận'}
                </button>
              </div>
            </form>
          </div>
        </div>
      ) : null}

      <VinaCopilotDrawer
        botName="ReconcileCopilot"
        roleLabel="Kế toán công nợ & Đối soát 3PL"
        providerLabel="Gemini 3.5 Flash"
        suggestedPrompts={[
          'Tổng hợp tuổi nợ AR/AP quá hạn và dự phòng TT48',
          'Danh sách tranh chấp và sai lệch đang mở',
          'Kiểm tra hạn mức tín dụng đối tác',
          'Chạy đối soát 3 chiều tự động ngay'
        ]}
        welcomeMessage="Xin chào! Tôi là ReconcileCopilot (Gemini 3.5 Flash AI) — trợ lý Đối soát 3 Chiều & Công nợ AR/AP TT48 theo luồng 7 bước. Tôi có thể kiểm tra tuổi nợ quá hạn, danh sách tranh chấp, hạn mức tín dụng đối tác hoặc chạy khớp lệnh 3 chiều (qua Thẻ Xác Nhận)."
        onActionConfirmed={() => bump()}
      />
    </>
  )
}
