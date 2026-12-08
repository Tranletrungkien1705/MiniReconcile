const base = '/api/v1'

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

  // Partners & Ledger
  partners: (p) => req(typeof p === 'string' ? `/partners${p ? `?q=${encodeURIComponent(p)}` : ''}` : `/partners${qs(p)}`),
  partner: (id) => req(`/partners/${id}`),
  createPartner: (b) => req('/partners', { method: 'POST', body: b }),
  updatePartner: (id, b) => req(`/partners/${id}`, { method: 'PUT', body: b }),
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
  exportExcelUrl: () => `${base}/export/reconcile.xlsx`,
  exportPdfUrl: (opts = {}) => `${base}/export/reconcile.pdf${qs(opts)}`,
  exportExcel: () => downloadFile(`${base}/export/reconcile.xlsx`, {}, 'MiniReconcile-DoiSoat.xlsx'),
  exportPdf: (opts = {}) => downloadFile(`${base}/export/reconcile.pdf${qs(opts)}`, {}, 'MiniReconcile-BienBan.pdf'),
  exportAgingExcel: () => downloadFile(`${base}/export/aging.xlsx`, {}, 'MiniReconcile-TuoiNo.xlsx'),
  exportAgingPdf: () => downloadFile(`${base}/export/aging.pdf`, {}, 'MiniReconcile-TuoiNo.pdf'),
  exportBiExcel: () => downloadFile(`${base}/export/bi.xlsx`, {}, 'MiniReconcile-BI.xlsx'),
  exportBiPdf: () => downloadFile(`${base}/export/bi.pdf`, {}, 'MiniReconcile-BI.pdf'),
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
