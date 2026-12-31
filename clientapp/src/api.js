const base = '/api/v1'

/** Số người dùng nhập; chỉ bỏ trống mới lấy mặc định, số 0 giữ nguyên. */
export const num = (v, d = 0) => (v === '' || v == null || Number.isNaN(Number(v)) ? d : Number(v))

async function req(path, opts = {}) {
  const res = await fetch(base + path, {
    headers: { 'Content-Type': 'application/json' },
    credentials: 'same-origin',
    ...opts,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  })
  const text = await res.text()
  let data = null
  try { data = text ? JSON.parse(text) : null } catch { data = { error: text } }
  if (!res.ok) throw new Error(data?.error || data?.msg || `Lỗi HTTP ${res.status}`)
  return { data, cache: res.headers.get('X-Cache') }
}

export async function downloadFile(url, opts = {}, fallbackName = 'export.bin') {
  const headers = {}
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json'
  const res = await fetch(url, {
    credentials: 'same-origin',
    method: opts.method || 'GET',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
  })
  if (!res.ok) {
    let msg = `Lỗi xuất tệp HTTP ${res.status}`
    try {
      const data = await res.json()
      msg = data?.error || data?.message || msg
    } catch { /* ignore */ }
    throw new Error(msg)
  }
  const blob = await res.blob()
  const cd = res.headers.get('Content-Disposition') || ''
  const match = cd.match(/filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i)
  const fileName = decodeURIComponent(match?.[1] || match?.[2] || fallbackName)
  const objUrl = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = objUrl
  a.download = fileName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(objUrl), 1500)
}

const qs = (obj) => {
  const sp = new URLSearchParams()
  Object.entries(obj || {}).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') sp.set(k, String(v))
  })
  const s = sp.toString()
  return s ? `?${s}` : ''
}

export const api = {
  dashboard: () => req('/dashboard'),
  workflowSummary: () => req('/workflow-summary'),

  // Partners & Ledger
  partners: (p) => req(typeof p === 'string' ? `/partners${p ? `?q=${encodeURIComponent(p)}` : ''}` : `/partners${qs(p)}`),
  partner: (id) => req(`/partners/${id}`),
  createPartner: (b) => req('/partners', { method: 'POST', body: b }),
  updatePartner: (id, b) => req(`/partners/${id}`, { method: 'PUT', body: b }),
  savePartnerMedia: (id, b) => req(`/partners/${id}/media`, { method: 'PUT', body: b }),
  deletePartner: (id) => req(`/partners/${id}`, { method: 'DELETE' }),
  addEntry: (id, b) => req(`/partners/${id}/entries`, { method: 'POST', body: b }),
  updateEntry: (id, b) => req(`/entries/${id}`, { method: 'PUT', body: b }),
  deleteEntry: (id) => req(`/entries/${id}`, { method: 'DELETE' }),

  // Statements
  statements: (p) => req(typeof p === 'number' ? `/statements?status=${p}` : `/statements${qs(p)}`),
  statement: (id) => req(`/statements/${id}`),
  createStatement: (b) => req('/statements', { method: 'POST', body: b }),
  setStatus: (id, status, note) => req(`/statements/${id}/status`, { method: 'POST', body: { status, note } }),
  deleteStatement: (id) => req(`/statements/${id}`, { method: 'DELETE' }),

  // AR/AP Aging & TT48/2019
  aging: (p) => req(`/aging${qs(p)}`),
  partnerAging: (id) => req(`/aging/partners/${id}`),
  agingView: (p, scope, signal) => req('/aging' + qs({ ...p, agingView: true }), {
    cache: 'no-store', redirect: 'error', _vcRefreshRetried: true, signal,
    headers: { 'X-Reconcile-Aging-Org': scope.orgId, 'X-Reconcile-Aging-Actor': scope.actorDigest }
  }),
  agingPartnerView: (partnerId, date, scope, partnerDigest, signal) => req('/aging/partners/' + partnerId + qs({ asOf: date, agingView: true }), {
    cache: 'no-store', redirect: 'error', _vcRefreshRetried: true, signal,
    headers: { 'X-Reconcile-Aging-Org': scope.orgId, 'X-Reconcile-Aging-Actor': scope.actorDigest,
      'X-Reconcile-Aging-Partner': partnerDigest }
  }),

  // 3-Way Auto-Matching Workbench & Rules
  threeWay: () => req('/three-way'),
  runThreeWay: (ruleId) => req('/three-way/run', { method: 'POST', body: { ruleId: ruleId || null } }),
  manualMatch: (b) => req('/three-way/manual-match', { method: 'POST', body: b }),
  unmatchGroup: (groupCode) => req('/three-way/unmatch', { method: 'POST', body: { groupCode } }),

  bankLines: (p) => req(`/three-way/bank-lines${qs(p)}`),
  createBankLine: (b) => req('/three-way/bank-lines', { method: 'POST', body: b }),
  updateBankLine: (id, b) => req(`/three-way/bank-lines/${id}`, { method: 'PUT', body: b }),
  deleteBankLine: (id) => req(`/three-way/bank-lines/${id}`, { method: 'DELETE' }),

  platformLines: (p) => req(`/three-way/platform-lines${qs(p)}`),
  createPlatformLine: (b) => req('/three-way/platform-lines', { method: 'POST', body: b }),
  updatePlatformLine: (id, b) => req(`/three-way/platform-lines/${id}`, { method: 'PUT', body: b }),
  deletePlatformLine: (id) => req(`/three-way/platform-lines/${id}`, { method: 'DELETE' }),

  toleranceRules: (p) => req(`/tolerance-rules${qs(p)}`),
  createToleranceRule: (b) => req('/tolerance-rules', { method: 'POST', body: b }),
  updateToleranceRule: (id, b) => req(`/tolerance-rules/${id}`, { method: 'PUT', body: b }),
  deleteToleranceRule: (id) => req(`/tolerance-rules/${id}`, { method: 'DELETE' }),

  // Dispute Tickets
  disputes: (p) => req(`/disputes${qs(p)}`),
  dispute: (id) => req(`/disputes/${id}`),
  createDispute: (b) => req('/disputes', { method: 'POST', body: b }),
  updateDispute: (id, b) => req(`/disputes/${id}`, { method: 'PUT', body: b }),
  deleteDispute: (id) => req(`/disputes/${id}`, { method: 'DELETE' }),
  transitionDispute: (id, b) => req(`/disputes/${id}/transition`, { method: 'POST', body: b }),
  addDisputeComment: (id, b) => req(`/disputes/${id}/comments`, { method: 'POST', body: b }),

  // Orgs & Switcher
  orgs: (p) => req(`/orgs${qs(p)}`),
  createOrg: (b) => req('/orgs', { method: 'POST', body: b }),
  updateOrg: (id, b) => req(`/orgs/${id}`, { method: 'PUT', body: b }),
  deleteOrg: (id) => req(`/orgs/${id}`, { method: 'DELETE' }),
  switchOrg: (id) => req(`/orgs/${id}/switch`, { method: 'POST' }),
  rotateOrgKey: (id) => req(`/orgs/${id}/rotate-key`, { method: 'POST' }),

  // Reports & Exports
  reconBi: () => req('/reports/recon-bi'),
  dsoLeakageBi: () => req('/reports/dso-leakage-bi'),

  // Wave 2 & 3: Importer, Dry-Run, Maker-Checker, Reversal, Credit Check, Portal
  importStatements: (b) => req('/imports/statements', { method: 'POST', body: b }),
  importBatches: (p) => req(`/imports/batches${qs(p)}`),
  importBatch: (id) => req(`/imports/batches/${id}`),
  dryRunRule: (id) => req(`/tolerance-rules/${id}/dry-run`, { method: 'POST' }),
  smartRunThreeWay: (ruleId) => req('/three-way/smart-run', { method: 'POST', body: { ruleId: ruleId || null } }),
  proposeWriteOff: (id, b) => req(`/disputes/${id}/propose-writeoff`, { method: 'POST', body: b }),
  approveWriteOff: (id, b) => req(`/disputes/${id}/approve-writeoff`, { method: 'POST', body: b }),
  rejectWriteOff: (id, b) => req(`/disputes/${id}/reject-writeoff`, { method: 'POST', body: b }),
  reverseLedger: (id, b) => req(`/ledger/${id}/reverse`, { method: 'POST', body: b }),
  creditCheck: (partnerCode, orderAmount) => req(`/credit-check${qs({ partnerCode, orderAmount })}`),
  issuePortalToken: (statementId, actor = 'recon_ops') => req(`/statements/${statementId}/issue-portal-token`, { method: 'POST', body: { actor } }),
  portalTokens: (q = '') => req(`/portal-tokens${qs({ q })}`),
  portalStatement: (token) => req(`/portal/${encodeURIComponent(token)}`),
  portalWorkspaceDetail: (token) => req(`/portal/${encodeURIComponent(token)}/detail`),
  respondPortal: (token, b) => req(`/portal/${encodeURIComponent(token)}/respond`, { method: 'POST', body: b }),
  exportPortalConfirmationLetterPdf: (token, statementNo) =>
    downloadFile(`${base}/portal/${encodeURIComponent(token)}/confirmation-letter.pdf`, {}, `Thu-Xac-Nhan-Cong-No-${statementNo || token}.pdf`),
  exportPortalStatementExcel: (token, statementNo) =>
    downloadFile(`${base}/portal/${encodeURIComponent(token)}/statement.xlsx`, {}, `${statementNo || 'MiniReconcile-Portal'}.xlsx`),

  // Wave 2 & 3 Masters
  bankAccounts: (p) => req(`/bank-accounts${qs(p)}`),
  createBankAccount: (b) => req('/bank-accounts', { method: 'POST', body: b }),
  updateBankAccount: (id, b) => req(`/bank-accounts/${id}`, { method: 'PUT', body: b }),
  deleteBankAccount: (id) => req(`/bank-accounts/${id}`, { method: 'DELETE' }),

  marketplaceChannels: (p) => req(`/marketplace-channels${qs(p)}`),
  createMarketplaceChannel: (b) => req('/marketplace-channels', { method: 'POST', body: b }),
  updateMarketplaceChannel: (id, b) => req(`/marketplace-channels/${id}`, { method: 'PUT', body: b }),
  deleteMarketplaceChannel: (id) => req(`/marketplace-channels/${id}`, { method: 'DELETE' }),

  shippingCarriers: (p) => req(`/shipping-carriers${qs(p)}`),
  createShippingCarrier: (b) => req('/shipping-carriers', { method: 'POST', body: b }),
  updateShippingCarrier: (id, b) => req(`/shipping-carriers/${id}`, { method: 'PUT', body: b }),
  deleteShippingCarrier: (id) => req(`/shipping-carriers/${id}`, { method: 'DELETE' }),

  paymentTerms: (p) => req(`/payment-terms${qs(p)}`),
  createPaymentTerm: (b) => req('/payment-terms', { method: 'POST', body: b }),
  updatePaymentTerm: (id, b) => req(`/payment-terms/${id}`, { method: 'PUT', body: b }),
  deletePaymentTerm: (id) => req(`/payment-terms/${id}`, { method: 'DELETE' }),

  varianceReasons: (p) => req(`/variance-reasons${qs(p)}`),
  createVarianceReason: (b) => req('/variance-reasons', { method: 'POST', body: b }),
  updateVarianceReason: (id, b) => req(`/variance-reasons/${id}`, { method: 'PUT', body: b }),
  deleteVarianceReason: (id) => req(`/variance-reasons/${id}`, { method: 'DELETE' }),

  fiscalPeriods: (p) => req(`/fiscal-periods${qs(p)}`),
  createFiscalPeriod: (b) => req('/fiscal-periods', { method: 'POST', body: b }),
  closeFiscalPeriod: (id, b) => req(`/fiscal-periods/${id}/close`, { method: 'POST', body: b }),

  nettingBatches: (p) => req(`/netting-batches${qs(p)}`),
  nettingBatch: (id) => req(`/netting-batches/${id}`),
  createNettingBatch: (b) => req('/netting-batches', { method: 'POST', body: b }),
  approveNettingBatch: (id, b) => req(`/netting-batches/${id}/approve`, { method: 'POST', body: b }),

  auditLogs: (p) => req(`/audit-logs${qs(p)}`),

  exportExcelUrl: () => `${base}/export/reconcile.xlsx`,
  exportPdfUrl: (opts = {}) => `${base}/export/reconcile.pdf${qs(opts)}`,
  exportExcel: () => downloadFile(`${base}/export/reconcile.xlsx`, {}, 'MiniReconcile-DoiSoat.xlsx'),
  exportPdf: (opts = {}) => downloadFile(`${base}/export/reconcile.pdf${qs(opts)}`, {}, 'MiniReconcile-BienBan.pdf'),
  exportConfirmationLetterPdf: (opts = {}) => downloadFile(`${base}/export/confirmation-letter.pdf${qs(opts)}`, {}, 'Thu-Xac-Nhan-Cong-No.pdf'),
  exportAgingExcel: () => downloadFile(`${base}/export/aging.xlsx`, {}, 'MiniReconcile-TuoiNo.xlsx'),
  exportAgingPdf: () => downloadFile(`${base}/export/aging.pdf`, {}, 'MiniReconcile-TuoiNo.pdf'),
  exportBiExcel: () => downloadFile(`${base}/export/bi.xlsx`, {}, 'MiniReconcile-BI.xlsx'),
  exportBiPdf: () => downloadFile(`${base}/export/bi.pdf`, {}, 'MiniReconcile-BI.pdf'),
  exportLeakageBiExcel: () => downloadFile(`${base}/export/leakage-bi.xlsx`, {}, 'MiniReconcile-DSO-Leakage.xlsx'),
  exportLeakageBiPdf: () => downloadFile(`${base}/export/leakage-bi.pdf`, {}, 'MiniReconcile-DSO-Leakage.pdf'),
  exportTableExcel: (payload) => downloadFile(`${base}/export/table.xlsx`, { method: 'POST', body: payload }, payload?.fileName || 'minireconcile-table.xlsx'),
  exportTablePdf: (payload) => downloadFile(`${base}/export/table.pdf`, { method: 'POST', body: payload }, payload?.fileName || 'minireconcile-table.pdf')
}

export const fmtMoney = (n) => (Number(n || 0)).toLocaleString('vi-VN') + 'đ'
export const fmtDate = (s) => s ? new Date(s).toLocaleDateString('vi-VN') : '—'
export const fmtDateTime = (s) => s ? new Date(s).toLocaleString('vi-VN') : '—'
export const SSTATUS = ['Nháp', 'Đã gửi', 'Đã xác nhận', 'Khiếu nại', 'Đã chốt']
export const DISPUTE_STATUSES = [
  { value: 0, label: 'Chưa khớp', short: 'Unmatched', css: 'secondary' },
  { value: 1, label: 'Đang điều tra', short: 'Investigating', css: 'info' },
  { value: 2, label: 'Đang khiếu nại', short: 'Disputed', css: 'warning' },
  { value: 3, label: 'Đã giải quyết', short: 'Resolved', css: 'success' },
  { value: 4, label: 'Xóa lệch (Write-Off)', short: 'WriteOff', css: 'dark' }
]
export const PARTNER_TYPES = ['Dealer', 'Marketplace', 'Carrier', 'Supplier', 'Insurer', 'B2B']
