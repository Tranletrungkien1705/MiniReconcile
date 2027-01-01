import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Routes, Route, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api } from './api'
import { Flash, Icon, Modal } from './components/Ui'
import ReconcilePending from './components/ReconcilePending.jsx'
import { VinaNotifBell, VinaRowDetailHost, VinaLanguageSwitcher, VinaSkyTopbar } from './vinacore-ui/index.js'
import { VinaCopilotDrawer } from './vinacore-ui/components/VinaCopilotDrawer'
import { VinaConsentCheckbox, submitVinaConsent, validateVinaConsentState } from './vinacore-ui/components/VinaConsentCheckbox'
import { VinaPageExportProvider, useVinaPageExportContext } from './vinacore-ui/components/VinaPageExportContext'
import { Dashboard } from './pages/DashboardPage'
import { AgingPage } from './pages/DashboardAging'
import { ThreeWayPage, DisputesPage } from './pages/ThreeWayDisputes'
import { PartnersPage, PartnerFormModal, StatementsPage, StatementForm } from './pages/PartnersStatements'
import { StatementDetailPage, PartnerDetailPage, DisputeDetailPage } from './pages/ReconcileWorkspaces'
import { ReconBiPage, ToleranceRulesPage, OrgsPage } from './pages/BiMasters'
import { ImportBatchesPage, NettingBatchesPage, ChannelsLogisticsMasterPage, TermsReasonsPeriodsAuditPage } from './pages/Wave23EnterprisePages'
import { ImportBatchDetailPage, NettingBatchDetailPage } from './pages/Wave23DetailWorkspaces'
import { PortalConfirmFullPage } from './pages/PortalConfirmFullPage'

const G1 = 'Dữ liệu đầu vào', G2 = 'Đối chiếu & xử lý chênh lệch', G3 = 'Cấn trừ & công nợ', G4 = 'Báo cáo & kiểm soát'
const MODULES = [
  {
    key: 'intake', label: 'Danh bạ & Nạp sao kê', icon: 'file', path: '/',
    match: (p) => p === '/' || p.startsWith('/partners') || p.startsWith('/masters/channels') || p.startsWith('/imports'),
    subs: [
      { to: '/', label: 'Tổng quan điều hành', icon: 'dash', end: true, group: G1 },
      { to: '/partners', label: 'Đối tác Công nợ & Sổ cái', icon: 'users', group: G1 },
      { to: '/masters/channels', label: 'Ngân hàng / Sàn / Vận chuyển COD', icon: 'bar', group: G1 },
      { to: '/imports', label: 'Nhập sao kê ngân hàng', icon: 'file', group: G1 }
    ]
  },
  {
    key: 'threeway', label: 'Đối chiếu & Xử lý chênh lệch', icon: 'threeway', path: '/three-way',
    match: (p) => p.startsWith('/three-way') || p.startsWith('/disputes') || p.startsWith('/masters/rules'),
    subs: [
      { to: '/three-way', label: 'Đối chiếu 3 bên', icon: 'threeway', group: G2 },
      { to: '/masters/rules', label: 'Mức chênh lệch cho phép', icon: 'sliders', group: G2 },
      { to: '/disputes', label: 'Xử lý Tiền treo & Lệch phí', icon: 'dispute', group: G2 }
    ]
  },
  {
    key: 'netting', label: 'Cấn trừ & Xác nhận công nợ', icon: 'aging', path: '/ar/netting',
    match: (p) => p.toLowerCase().startsWith('/aging') || p.startsWith('/statements') || p.startsWith('/ar/') || p.startsWith('/portal'),
    subs: [
      { to: '/statements', label: 'Bảng đối soát định kỳ', icon: 'doc', group: G3 },
      { to: '/ar/netting', label: 'Bù trừ công nợ phải thu – phải trả', icon: 'sliders', group: G3 },
      { to: '/portal/PORTAL-GP-202601', label: 'Cổng xác nhận của đối tác', icon: 'doc', group: G3 },
      { to: '/aging', label: 'Tuổi nợ phải thu / phải trả', icon: 'aging', group: G3 }
    ]
  },
  {
    key: 'bi', label: 'Báo cáo & Quản trị', icon: 'bar', path: '/reports',
    match: (p) => p.startsWith('/reports') || p.startsWith('/masters/periods') || p.startsWith('/masters/orgs') || p === '/Org',
    subs: [
      { to: '/reports', label: 'Báo cáo & biểu đồ', icon: 'bar', group: G4 },
      { to: '/masters/periods', label: 'Khóa sổ, điều khoản & nhật ký', icon: 'doc', group: G4 },
      { to: '/masters/orgs', label: 'Tổ chức / Đơn vị', icon: 'org', group: G4 }
    ]
  }
]

const ALL_SUBS = MODULES.flatMap(m => m.subs)

// Chỉ các màn hình dạng bảng/báo cáo/chứng từ mới được hiển thị nút Xuất Excel / PDF.
const EXPORT_ROUTES = ['/partners', '/masters/partners', '/statements', '/aging', '/three-way', '/imports', '/disputes', '/reports', '/ar/netting', '/masters/channels', '/masters/periods']

const findActiveSub = (pathname) => {
  const lp = pathname.toLowerCase()
  const exact = ALL_SUBS.find(s => lp === s.to.toLowerCase())
  if (exact) return exact
  const mod = MODULES.find(m => m.match(pathname)) || MODULES[0]
  return mod.subs[0]
}

function Layout({ orgState, session, onStartSsoLogin, onLogout, onTrigger, flash, onFlash, onOpenConsent }) {
  const loc = useLocation()
  const nav = useNavigate()
  const { exportConfig } = useVinaPageExportContext()
  const [cmdOpen, setCmdOpen] = useState(false)
  const [cmdQ, setCmdQ] = useState('')
  const [exportBusy, setExportBusy] = useState('')
  const [sessionModalOpen, setSessionModalOpen] = useState(false)
  const downOnCmdBackdrop = useRef(false)

  const activeMod = useMemo(() => MODULES.find(m => m.match(loc.pathname)) || MODULES[0], [loc.pathname])
  const activeSub = useMemo(() => ALL_SUBS.find(s => loc.pathname.toLowerCase() === s.to.toLowerCase()) || activeMod.subs[0], [activeMod, loc.pathname])

  const skyGroups = useMemo(() => [
    {
      id: 'intake',
      label: G1,
      items: MODULES[0].subs.map(s => ({ id: s.to, label: s.label, to: s.to, end: s.end }))
    },
    {
      id: 'threeway',
      label: G2,
      items: MODULES[1].subs.map(s => ({ id: s.to, label: s.label, to: s.to }))
    },
    {
      id: 'netting',
      label: G3,
      items: MODULES[2].subs.map(s => ({ id: s.to, label: s.label, to: s.to }))
    },
    {
      id: 'bi',
      label: G4,
      items: MODULES[3].subs.map(s => ({ id: s.to, label: s.label, to: s.to }))
    }
  ], [])

  const exportAllowed = EXPORT_ROUTES.some(r => loc.pathname.toLowerCase() === r.toLowerCase()) ||
    /^\/(statements|partners|disputes|imports|ar\/netting)\/[^/]+$/i.test(loc.pathname)
  const canExcel = exportAllowed && typeof exportConfig?.onExportExcel === 'function'
  const canPdf = exportAllowed && typeof exportConfig?.onExportPdf === 'function'

  useEffect(() => {
    const h = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') { e.preventDefault(); setCmdOpen(v => !v); setCmdQ('') }
      else if (e.key === 'Escape') { setCmdOpen(false); setSessionModalOpen(false) }
    }
    window.addEventListener('keydown', h)
    return () => window.removeEventListener('keydown', h)
  }, [])

  const cmdItems = useMemo(() => {
    const all = [
      { label: 'Bảng điều khiển công nợ', cat: 'Điều hành', to: '/' },
      { label: 'Báo cáo & biểu đồ đối soát', cat: 'Điều hành', to: '/reports' },
      { label: 'Bàn làm việc Đối soát 3 Chiều', cat: 'Đối soát', to: '/three-way' },
      { label: 'Lịch sử Import Sao kê Đa nguồn', cat: 'Đối soát', to: '/imports' },
      { label: 'Tranh chấp & Phê duyệt Write-Off', cat: 'Ngoại lệ', to: '/disputes' },
      { label: 'Phân tích tuổi nợ phải thu / phải trả', cat: 'Công nợ', to: '/aging' },
      { label: 'Danh bạ Đối tác & Sổ cái', cat: 'Master', to: '/partners' },
      { label: 'Bảng đối soát định kỳ', cat: 'Công nợ', to: '/statements' },
      { label: 'Bù trừ công nợ phải thu – phải trả', cat: 'Công nợ', to: '/ar/netting' },
      { label: 'Portal Đối tác Xác nhận OTP', cat: 'Portal', to: '/portal/PORTAL-GP-202601' },
      { label: 'Ngân hàng 112, Sàn TMĐT & NVC COD', cat: 'Master', to: '/masters/channels' },
      { label: 'Quy tắc Ngưỡng dung sai (Dry-Run)', cat: 'Master', to: '/masters/rules' },
      { label: 'Kỳ Khóa sổ, Điều khoản TT & Audit Log', cat: 'Quản trị', to: '/masters/periods' },
      { label: 'Quản trị Tổ chức & Đơn vị', cat: 'Master', to: '/masters/orgs' }
    ]
    const k = cmdQ.trim().toLowerCase()
    return k ? all.filter(x => x.label.toLowerCase().includes(k) || x.cat.toLowerCase().includes(k)) : all
  }, [cmdQ])

  const handleOrgSwitch = async (id) => {
    await api.switchOrg(id)
    window.location.reload()
  }

  const handleExport = async (kind) => {
    if (exportBusy) return
    setExportBusy(kind)
    try {
      const fn = kind === 'xlsx' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf
      if (!exportAllowed || typeof fn !== 'function') return
      await fn()
      onFlash?.(true, `Đã xuất ${kind === 'xlsx' ? 'Excel (.xlsx)' : 'PDF (.pdf)'} cho màn hình: ${exportConfig?.title || activeSub?.label}.`)
    } catch (e) {
      onFlash?.(false, e?.message || 'Xuất tệp thất bại.')
    } finally {
      setExportBusy('')
    }
  }

  const ssoRegisterUrl = session?.ssoRegisterUrl || 'https://minisso-pw2f.onrender.com/register'
  const ssoPortalUrl = session?.ssoPortalUrl || 'https://minisso-pw2f.onrender.com/portal'

  return (
    <div className={'vsky-shell' + (['/aging','/Aging'].includes(loc.pathname) ? ' reconcile-aging-shell' : '')}>
      <VinaRowDetailHost />
      <VinaSkyTopbar
        brandName="MiniReconcile"
        brandMark="MR"
        brandIcon={<Icon name="brand" size={16} />}
        onBrandClick={() => nav('/')}
        groups={skyGroups}
        activePath={loc.pathname}
        onNavigate={(item) => { if (item.to) nav(item.to) }}
        showAppSwitcher={true}
        rightSlot={
          <>
            <VinaNotifBell />
            <VinaLanguageSwitcher />
            {orgState.items?.length > 0 && (
              <select aria-label="Chuyển tổ chức" className="vc-org-select" value={orgState.currentOrgId || ''} onChange={e => handleOrgSwitch(e.target.value)}>
                {orgState.items.length === 0 && <option value="">— Chưa có tổ chức —</option>}
                {orgState.items.map(o => <option key={o.id} value={o.id}>{o.name}</option>)}
              </select>
            )}
            <button type="button" className="vc-top-btn rec-cmd-btn" onClick={() => { setCmdOpen(true); setCmdQ('') }} aria-label="Tìm nhanh màn hình">
              <Icon name="search" size={14} /> <span className="vc-kbd">Ctrl+K</span>
            </button>
            {session?.authenticated ? (
              <div className="vc-sso-pill">
                <button
                  type="button"
                  style={{ border: 'none', background: 'transparent', color: '#0f172a', fontWeight: 700, cursor: 'pointer', display: 'inline-flex', alignItems: 'center', gap: 5, padding: 0, fontFamily: 'inherit', fontSize: 12 }}
                  aria-label={session.name || session.email || 'Tài khoản'} onClick={() => setSessionModalOpen(true)}
                >
                  {session.tenant && <span className="vc-sso-tenant">{session.tenant}</span>}
                  <span className="vc-sso-name">{session.name || session.email || 'Tài khoản'}</span>
                </button>
                <button type="button" className="vc-sso-logout" onClick={onLogout}>Đăng xuất</button>
              </div>
            ) : (
              <>
                <button type="button" className="vc-top-btn sso" onClick={onStartSsoLogin}>
                  Đăng nhập MiniSSO
                </button>
                <a className="vc-top-btn" href={ssoRegisterUrl} target="_blank" rel="noreferrer">
                  Đăng ký
                </a>
              </>
            )}
          </>
        }
      />

      <main className="vsky-main">
        <div className="vc-subbar">
          <div className="breadcrumb"><span>{activeMod.label}</span><span>/</span><strong>{exportConfig?.title || activeSub?.label}</strong></div>
          <div className="row">
            {canExcel && (
              <button
                type="button"
                className="btn ghost sm"
                disabled={!!exportBusy}
                onClick={() => handleExport('xlsx')}
                title={`Xuất Excel (.xlsx) · ${exportConfig?.title || activeSub?.label}`}
              >
                <Icon name="file" size={13} /> {exportBusy === 'xlsx' ? 'Đang xuất...' : 'Xuất Excel (.xlsx)'}
              </button>
            )}
            {canPdf && (
              <button
                type="button"
                className="btn ghost sm"
                disabled={!!exportBusy}
                onClick={() => handleExport('pdf')}
                title={`In / Tải PDF · ${exportConfig?.title || activeSub?.label}`}
              >
                <Icon name="printer" size={13} /> {exportBusy === 'pdf' ? 'Đang tạo...' : 'In / Tải PDF'}
              </button>
            )}
            <button type="button" className="btn ghost sm" onClick={() => onTrigger('newPartner')}>+ Thêm đối tác</button>
            <button type="button" className="btn sm" onClick={() => onTrigger('newStatement')}><Icon name="plus" size={14} /> Lập bảng đối soát</button>
          </div>
        </div>
        <div className="content-body">
          <Flash msg={flash} />
          <Outlet />
        </div>
      </main>

      {cmdOpen && (
        <div
          className="modal-bg"
          onMouseDown={e => { downOnCmdBackdrop.current = e.target === e.currentTarget }}
          onClick={e => { if (downOnCmdBackdrop.current && e.target === e.currentTarget) setCmdOpen(false); downOnCmdBackdrop.current = false }}
        >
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

      {sessionModalOpen && (
        <Modal
          title="Tài khoản MiniSSO"
          small
          onClose={() => setSessionModalOpen(false)}
          footer={
            <>
              <button type="button" className="btn gray sm" onClick={() => setSessionModalOpen(false)}>Đóng</button>
              <a className="btn ghost sm" href={ssoPortalUrl} target="_blank" rel="noreferrer">Mở MiniSSO Portal</a>
              <button type="button" className="btn danger sm" onClick={onLogout}>Đăng xuất</button>
            </>
          }
        >
          <div className="dl" style={{ gridTemplateColumns: 'minmax(0,1fr)' }}>
            <div className="dl-item"><span className="k">Họ tên</span><span className="v">{session?.name || '—'}</span></div>
            <div className="dl-item"><span className="k">Email</span><span className="v mono">{session?.email || '—'}</span></div>
            <div className="dl-item"><span className="k">Tổ chức / Đơn vị</span><span className="v mono">{session?.tenant || '—'}</span></div>
            <div className="dl-item"><span className="k">Vai trò</span><span className="v mono">{(session?.roles || []).join(', ') || 'ArApAccountant'}</span></div>
          </div>
          <div className="row" style={{ marginTop: 12 }}>
            <button type="button" className="btn ghost sm" onClick={() => { setSessionModalOpen(false); onOpenConsent() }}>Cài đặt Quyền riêng tư (NĐ 13)</button>
          </div>
        </Modal>
      )}
    </div>
  )
}

export default function App() {
  const nav = useNavigate()
  const [orgState, setOrgState] = useState({ currentOrgId: '', items: [] })
  const loc = useLocation()
  const loggingOutRef = useRef(false)
  const [ssoError, setSsoError] = useState(() => new URLSearchParams(window.location.search).get('sso_error') || '')
  const [session, setSession] = useState({
    checked: false,
    authenticated: false,
    name: null,
    email: null,
    tenant: null,
    roles: [],
    ssoLoginUrl: '/api/auth/sso/login',
    ssoRegisterUrl: 'https://minisso-pw2f.onrender.com/register',
    ssoPortalUrl: 'https://minisso-pw2f.onrender.com/portal'
  })
  const [showPartnerForm, setShowPartnerForm] = useState(false)
  const [stmtPartnerInit, setStmtPartnerInit] = useState(null)
  const [showStmtForm, setShowStmtForm] = useState(false)
  const openPartnerFull = useCallback((pid) => { if (pid) nav(`/partners/${pid}`) }, [nav])
  const openStatementFull = useCallback((sid) => { if (sid) nav(`/statements/${sid}`) }, [nav])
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

  const showFlashMsg = useCallback((ok, text) => {
    setFlash({ ok, text })
    setTimeout(() => setFlash(cur => (cur?.text === text ? null : cur)), 5000)
  }, [])

  const fetchSession = useCallback(async () => {
    try {
      const r = await fetch('/api/auth/session', { credentials: 'same-origin' })
      if (r.ok) {
        const data = await r.json()
        setSession(prev => ({ ...prev, ...data, checked: true }))
      } else {
        setSession(prev => ({ ...prev, checked: true }))
      }
    } catch {
      setSession(prev => ({ ...prev, checked: true }))
    }
  }, [])

  useEffect(() => {
    const params = new URLSearchParams(window.location.search)
    if (params.get('sso_error')) {
      params.delete('sso_error')
      const clean = `${window.location.pathname}${params.toString() ? `?${params}` : ''}${window.location.hash}`
      window.history.replaceState({}, '', clean)
    }
    fetchSession()
  }, [fetchSession])

  const isPublicRoute = loc.pathname.startsWith('/portal')

  const startSsoLogin = useCallback(() => {
    const returnTo = `${window.location.pathname}${window.location.search}${window.location.hash}`
    const base = session?.ssoLoginUrl || '/api/auth/sso/login'
    window.location.assign(`${base}?returnTo=${encodeURIComponent(returnTo)}`)
  }, [session?.ssoLoginUrl])

  const ssoRetrying = Boolean(
    ssoError &&
      (() => {
        try {
          return sessionStorage.getItem('vc_sso_retried') !== '1'
        } catch {
          return false
        }
      })()
  )

  useEffect(() => {
    if (session.authenticated) {
      try { sessionStorage.removeItem('vc_sso_retried') } catch (err) { console.warn('sessionStorage remove failed:', err) }
      return
    }
    if (isPublicRoute || loggingOutRef.current || !session.checked) return
    if (!ssoError) {
      startSsoLogin()
      return
    }
    try {
      if (sessionStorage.getItem('vc_sso_retried') !== '1') {
        const t = setTimeout(() => {
          try { sessionStorage.setItem('vc_sso_retried', '1') } catch (err) { console.warn('sessionStorage set failed:', err) }
          startSsoLogin()
        }, 1200)
        return () => clearTimeout(t)
      }
    } catch (err) { console.warn('sessionStorage access failed:', err) }
  }, [isPublicRoute, session.checked, session.authenticated, ssoError, startSsoLogin])

  const handleLogout = useCallback(async () => {
    let ssoLogoutUrl = null
    try {
      const res = await fetch('/api/auth/logout', { method: 'POST', credentials: 'same-origin' })
      const data = await res.json().catch(() => ({}))
      ssoLogoutUrl = data?.ssoLogoutUrl || null
    } catch (err) {
      console.warn('Logout request failed:', err)
    }
    if (ssoLogoutUrl) loggingOutRef.current = true
    setSession(prev => ({ ...prev, authenticated: false, name: null, email: null, tenant: null, roles: [] }))
    if (ssoLogoutUrl) window.location.assign(ssoLogoutUrl)
  }, [])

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
        userId: session?.email || 'recon_specialist',
        email: session?.email || 'doisoat@minireconcile.vn',
        fullName: session?.name || 'Kế toán Công nợ & Đối soát 3PL',
        phone: '0904848202',
        role: (session?.roles && session.roles[0]) || 'ArApAccountant',
        systemCode: 'MiniReconcile',
        consentProfileAndLogin: consentState.consentProfileAndLogin,
        consentPreferencesAndAiHistory: consentState.consentPreferencesAndAiHistory
      })
      setConsentDone('Đã lưu tùy chọn đồng thuận NĐ 13/2023/NĐ-CP vào hệ thống kiểm toán.')
    } catch (ex) {
      setConsentErr(ex?.message || 'Không thể lưu đồng thuận.')
    } finally {
      setConsentBusy(false)
    }
  }

  const reloadOrgs = () => api.orgs().then(r => setOrgState(r.data)).catch(() => {})
  useEffect(() => { if (session.authenticated) reloadOrgs() }, [session.authenticated])

  const notify = (text) => { showFlashMsg(true, text); setRefreshKey(k => k + 1) }
  const bump = () => setRefreshKey(k => k + 1)
  const trigger = (action) => {
    if (action === 'newPartner') setShowPartnerForm(true)
    if (action === 'newStatement') { setStmtPartnerInit(null); setShowStmtForm(true) }
  }

  if (!isPublicRoute) {
    if (!session.checked || (!session.authenticated && (!ssoError || ssoRetrying))) {
      return (
        <ReconcilePending full scene="session" label="Đang đồng bộ phiên đăng nhập tập trung MiniSSO..." />
      )
    }
    if (!session.authenticated) {
      return (
        <div style={{ minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', padding: 24 }}>
          <div style={{ background: '#fff', borderRadius: 14, padding: '28px 26px', width: 'min(420px, 100%)', textAlign: 'center', boxShadow: '0 20px 44px -12px rgba(0,0,0,0.5)' }}>
            <h2 style={{ margin: '0 0 8px', fontSize: 18 }}>MiniReconcile</h2>
            <p className="muted" style={{ margin: '0 0 16px' }}>
              Đăng nhập tập trung MiniSSO chưa hoàn tất ({ssoError}). Vui lòng thử lại.
            </p>
            <button type="button" className="btn" style={{ width: '100%' }} onClick={startSsoLogin}>Đăng nhập qua MiniSSO</button>
          </div>
        </div>
      )
    }
  }

  return (
    <VinaPageExportProvider>
      <Routes>
        <Route path="/" element={<Layout orgState={orgState} session={session} onStartSsoLogin={startSsoLogin} onLogout={handleLogout} onTrigger={trigger} flash={flash} onFlash={showFlashMsg} onOpenConsent={() => { setConsentErr(''); setConsentDone(''); setShowConsent(true) }} />}>
          <Route index element={<Dashboard refreshKey={refreshKey} onOpenPartner={openPartnerFull} onNewStatement={() => trigger('newStatement')} />} />
          <Route path="aging" element={<AgingPage refreshKey={refreshKey} orgId={orgState.currentOrgId} session={session} />} />
          <Route path="Aging" element={<AgingPage refreshKey={refreshKey} orgId={orgState.currentOrgId} session={session} />} />
          <Route path="three-way" element={<ThreeWayPage refreshKey={refreshKey} />} />
          <Route path="imports" element={<ImportBatchesPage refreshKey={refreshKey} />} />
          <Route path="imports/:id" element={<ImportBatchDetailPage onChanged={bump} />} />
          <Route path="disputes" element={<DisputesPage refreshKey={refreshKey} />} />
          <Route path="disputes/:id" element={<DisputeDetailPage onChanged={bump} />} />
          <Route path="partners" element={<PartnersPage refreshKey={refreshKey} onOpenPartner={openPartnerFull} onChanged={bump} />} />
          <Route path="partners/:id" element={<PartnerDetailPage onChanged={bump} onOpenCreateStatement={pid => { setStmtPartnerInit(pid); setShowStmtForm(true) }} />} />
          <Route path="masters/partners" element={<PartnersPage refreshKey={refreshKey} onOpenPartner={openPartnerFull} onChanged={bump} />} />
          <Route path="statements" element={<StatementsPage refreshKey={refreshKey} onOpenStatement={openStatementFull} onNewStatement={() => trigger('newStatement')} onChanged={bump} />} />
          <Route path="statements/:id" element={<StatementDetailPage onChanged={bump} />} />
          <Route path="ar/netting" element={<NettingBatchesPage refreshKey={refreshKey} />} />
          <Route path="ar/netting/:id" element={<NettingBatchDetailPage onChanged={bump} />} />
          <Route path="portal" element={<PortalConfirmFullPage authenticated={Boolean(session.authenticated)} />} />
          <Route path="portal/:token" element={<PortalConfirmFullPage authenticated={Boolean(session.authenticated)} />} />
          <Route path="reports" element={<ReconBiPage refreshKey={refreshKey} />} />
          <Route path="masters/channels" element={<ChannelsLogisticsMasterPage refreshKey={refreshKey} />} />
          <Route path="masters/rules" element={<ToleranceRulesPage />} />
          <Route path="masters/periods" element={<TermsReasonsPeriodsAuditPage refreshKey={refreshKey} />} />
          <Route path="masters/orgs" element={<OrgsPage onSwitched={() => { reloadOrgs(); bump() }} />} />
          <Route path="Org" element={<OrgsPage onSwitched={() => { reloadOrgs(); bump() }} />} />
          <Route path="*" element={<Dashboard refreshKey={refreshKey} onOpenPartner={openPartnerFull} onNewStatement={() => trigger('newStatement')} />} />
        </Route>
      </Routes>

      {showPartnerForm && <PartnerFormModal onClose={() => setShowPartnerForm(false)} onSaved={m => { setShowPartnerForm(false); notify(m) }} />}
      {showStmtForm && <StatementForm initialPartnerId={stmtPartnerInit} onClose={() => setShowStmtForm(false)} onSaved={m => { setShowStmtForm(false); notify(m) }} />}

      {showConsent ? (
        <Modal title="Quyền riêng tư & Đồng thuận NĐ 13/2023/NĐ-CP" onClose={() => setShowConsent(false)}>
          <p className="muted" style={{ marginTop: 0 }}>
            Tùy chọn đồng thuận lưu trữ thông tin chuyên viên đối soát công nợ và lịch sử hội thoại ReconcileCopilot. (Chỉ bắt buộc khi đăng ký tài khoản tại MiniSSO).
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
        </Modal>
      ) : null}

      <VinaCopilotDrawer
        botName="ReconcileCopilot"
        roleLabel="Kế toán công nợ & Đối soát 3PL"
        providerLabel="Gemini 3.5 Flash"
        ssoLoginUrl="/api/auth/sso/login"
        suggestedPrompts={[
          'Tổng hợp tuổi nợ AR/AP quá hạn và dự phòng TT48',
          'Danh sách tranh chấp và sai lệch đang mở',
          'Kiểm tra hạn mức tín dụng đối tác',
          'Chạy đối soát 3 chiều tự động ngay'
        ]}
        welcomeMessage="Xin chào! Tôi là ReconcileCopilot (Gemini 3.5 Flash AI) — trợ lý Đối soát 3 Chiều & Công nợ AR/AP TT48 theo luồng 7 bước. Tôi có thể kiểm tra tuổi nợ quá hạn, danh sách tranh chấp, hạn mức tín dụng đối tác hoặc chạy khớp lệnh 3 chiều (qua Thẻ Xác Nhận)."
        onActionConfirmed={() => bump()}
      />
    </VinaPageExportProvider>
  )
}
