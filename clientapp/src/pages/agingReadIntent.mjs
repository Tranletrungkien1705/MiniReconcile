const guid = /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/
const zeroGuid = '00000000-0000-0000-0000-000000000000'
const own = (x,k) => Object.prototype.hasOwnProperty.call(x,k)
const shape = (x,keys) => !!x && typeof x === 'object' && !Array.isArray(x) &&
  Object.keys(x).length === keys.length && keys.every(k => own(x,k))
const text = x => typeof x === 'string'
const identity = x => text(x) && x.trim().length > 0
const money = x => typeof x === 'number' && Number.isFinite(x)
const count = x => Number.isSafeInteger(x) && x >= 0
const id = x => Number.isSafeInteger(x) && x > 0 && x <= 2147483647
const digest = async value => Array.from(new Uint8Array(await globalThis.crypto.subtle.digest('SHA-256',
  new TextEncoder().encode(value))), byte => byte.toString(16).padStart(2,'0')).join('')

export function agingIdentity(orgId, session) {
  const org = typeof orgId === 'string' ? orgId.toLowerCase() : ''
  const actor = session?.userId
  return session?.authenticated === true && session?.revoked !== true && guid.test(org) && org !== zeroGuid &&
    identity(actor) && actor.trim() === actor && actor.length <= 256 ? { orgId: org, actor } : null
}
export async function agingScope(identity) {
  if (!identity || !globalThis.crypto?.subtle) return null
  return { orgId: identity.orgId, actorDigest: await digest('MiniReconcile.AgingView.v1\n'+identity.orgId+'\n'+identity.actor) }
}
export async function agingPartnerDigest(scope, row) {
  return digest('MiniReconcile.AgingPartner.v1\n'+scope.orgId+'\n'+row.partnerId+'\n'+row.code)
}
export function rawAgingOwner(location) {
  return location && (location.pathname === '/aging' || location.pathname === '/Aging') && location.hash === ''
    ? location.pathname + location.search : null
}
export function sameAgingOwner(a,b) {
  return !!a && !!b && a.identity === b.identity && a.route === b.route &&
    a.refresh === b.refresh && a.intent === b.intent
}
export const AGING_VIEW_TTL = 60000
export const agingAlive = (snapshot, owner, now = Date.now()) =>
  !!snapshot && sameAgingOwner(snapshot.owner,owner) && Number.isFinite(snapshot.expiresAt) && now < snapshot.expiresAt

const summaryKeys = ['totalBalance','current','b0_30','b31_60','b61_90','over90','overdueTotal','tt48ProvisionTotal']
const summary = x => shape(x,summaryKeys) && summaryKeys.every(k => money(x[k]))
const date = x => {
  if (!text(x) || !/^\d{4}-\d{2}-\d{2}$/.test(x)) return false
  const d = new Date(x+'T00:00:00Z')
  return Number.isFinite(d.valueOf()) && d.toISOString().slice(0,10) === x
}
const dateEcho = (x,key) => text(x) && x.slice(0,10) === key &&
  (x.length === 10 || /^T00:00:00(?:\.0{1,7})?(?:Z|[+-]\d{2}:\d{2})?$/.test(x.slice(10)))
const knownIntent = p => p && ['AR','AP'].includes(p.type) && text(p.q) && p.q.trim() === p.q &&
  p.q.length <= 200 && id(p.page) && [15,25,50].includes(p.pageSize)
const tierKeys = ['tierCode','label','ratePct','exposureAmount','provisionAmount']
const rowKeys = ['partnerId','code','name','partnerType','direction','status','totalBalance','current',
  'b0_30','b31_60','b61_90','over90','overdueTotal','maxDaysOverdue','tt48RatePct','tt48Provision']
const rowMoney = ['totalBalance','current','b0_30','b31_60','b61_90','over90','overdueTotal','tt48Provision']
const scopeMatches = (view, scope) => view.orgId === scope.orgId && view.actorDigest === scope.actorDigest
export function decodeAgingList(raw, scope, intent) {
  if (!scope || !knownIntent(intent) || !shape(raw,['view','report'])) return null
  const {view,report} = raw
  if (!shape(view,['kind','orgId','actorDigest','type','q','requestedPage','pageSize','classificationDate']) ||
      view.kind !== 'aging-list-v1' || !scopeMatches(view,scope) || view.type !== intent.type ||
      view.q !== intent.q || view.requestedPage !== intent.page || view.pageSize !== intent.pageSize ||
      !date(view.classificationDate) || !shape(report,['asOf','arSummary','apSummary','tt48Tiers','paged']) ||
      !dateEcho(report.asOf,view.classificationDate) || !summary(report.arSummary) || !summary(report.apSummary) ||
      !Array.isArray(report.tt48Tiers)) return null
  const tiers = report.tt48Tiers
  if (tiers.some(t => !shape(t,tierKeys) || !identity(t.tierCode) || !identity(t.label) ||
      !count(t.ratePct) || !money(t.exposureAmount) || !money(t.provisionAmount)) ||
      new Set(tiers.map(t=>t.tierCode)).size !== tiers.length) return null
  const p = report.paged
  if (!shape(p,['items','totalCount','page','pageSize','totalPages']) || !Array.isArray(p.items) ||
      !count(p.totalCount) || p.pageSize !== intent.pageSize ||
      p.totalPages !== Math.max(1, Math.ceil(p.totalCount/p.pageSize)) ||
      p.page !== Math.min(intent.page,p.totalPages) ||
      p.items.length !== Math.min(p.pageSize,Math.max(0,p.totalCount-(p.page-1)*p.pageSize))) return null
  const ids = new Set(), codes = new Set()
  for (const row of p.items) {
    if (!shape(row,rowKeys) || !id(row.partnerId) || !identity(row.code) || !identity(row.name) ||
        !text(row.partnerType) || !text(row.status) || row.direction !== intent.type ||
        !count(row.maxDaysOverdue) || !count(row.tt48RatePct) || !rowMoney.every(k=>money(row[k])) ||
        ids.has(row.partnerId) || codes.has(row.code)) return null
    ids.add(row.partnerId); codes.add(row.code)
  }
  return Object.freeze({ ...report, classificationDate:view.classificationDate })
}
const itemKeys = ['docNo','entryDate','dueDate','remainingAmount','daysOverdue','bucket','tt48RatePct','tt48Provision']
const itemDate = x => text(x) && x.length >= 10 && date(x.slice(0,10))
const items = rows => Array.isArray(rows) && rows.every(x => shape(x,itemKeys) && identity(x.docNo) &&
  itemDate(x.entryDate) && (x.dueDate === null || itemDate(x.dueDate)) && money(x.remainingAmount) &&
  count(x.daysOverdue) && text(x.bucket) && count(x.tt48RatePct) && money(x.tt48Provision))
export function decodeAgingDetail(raw, scope, selected, classificationDate) {
  if (!shape(raw,['view','detail']) || !scope || !selected || !date(classificationDate)) return null
  const {view,detail} = raw
  if (!shape(view,['kind','orgId','actorDigest','partnerId','classificationDate']) ||
      view.kind !== 'aging-detail-v1' || !scopeMatches(view,scope) || view.partnerId !== selected.partnerId ||
      view.classificationDate !== classificationDate ||
      !shape(detail,['partnerId','code','name','partnerType','direction','arBalance','apBalance','tt48ProvisionTotal','arOpenItems','apOpenItems']) ||
      detail.partnerId !== selected.partnerId || detail.code !== selected.code || !identity(detail.name) ||
      !text(detail.partnerType) || !['AR','AP','Both'].includes(detail.direction) ||
      !['arBalance','apBalance','tt48ProvisionTotal'].every(k=>money(detail[k])) ||
      !items(detail.arOpenItems) || !items(detail.apOpenItems)) return null
  return Object.freeze(detail)
}
