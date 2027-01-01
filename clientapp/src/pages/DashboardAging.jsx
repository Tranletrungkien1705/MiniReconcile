import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { useLocation } from 'react-router-dom'
import { api, fmtDate, fmtMoney } from '../api'
import { AgingBars, Badge, Drawer, Icon, Pager } from '../components/Ui'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'
import { agingIdentity, agingScope, agingPartnerDigest, rawAgingOwner, sameAgingOwner, agingAlive,
  AGING_VIEW_TTL, decodeAgingList, decodeAgingDetail } from './agingReadIntent.mjs'
import ReconcilePending from '../components/ReconcilePending.jsx'
import './aging-read.css'

const initial = { type:'AR', q:'', page:1, pageSize:15, seq:0 }
const prettyDate = date => date ? date.split('-').reverse().join('/') : '—'
const shownMoney = value => value == null ? '—' : fmtMoney(value)
const currentRoute = () => rawAgingOwner(window.location)

export function AgingPage({ refreshKey, orgId, session }) {
  const loc = useLocation()
  const [intent, setIntent] = useState(initial)
  const intentRef = useRef(intent)
  const [draft, setDraft] = useState('')
  const [dirty, setDirty] = useState(false)
  const draftRef = useRef('')
  const [view, setView] = useState({phase:'waiting'})
  const [detailView, setDetailView] = useState(null)
  const [exportError,setExportError] = useState('')
  const readEpoch = useRef(0), detailEpoch = useRef(0)
  const activeRead = useRef(null), activeDetail = useRef(null)
  const identity = agingIdentity(orgId,session)
  const identityKey = identity ? JSON.stringify(identity) : ''
  const route = rawAgingOwner(loc)
  const owner = { identity:identityKey, route, refresh:refreshKey, intent:intent.seq }
  const liveOwner = useRef(owner)
  liveOwner.current = owner

  const clearDetail = useCallback(() => {
    ++detailEpoch.current
    activeDetail.current?.abort.abort()
    activeDetail.current = null
    setDetailView(null)
    setExportError('')
  }, [])
  const clearRead = useCallback((phase = 'held') => {
    ++readEpoch.current
    const current = activeRead.current
    current?.abort.abort()
    if (current?.timer) clearTimeout(current.timer)
    activeRead.current = null
    clearDetail()
    setView({phase})
  }, [clearDetail])

  const isLive = (captured) => !!captured.route && captured.route === currentRoute() &&
    sameAgingOwner(captured,liveOwner.current) && !document.hidden
  const isSnapshotLive = (snapshot) => activeRead.current?.snapshot === snapshot &&
    agingAlive(snapshot,liveOwner.current) && isLive(snapshot.owner)

  useEffect(() => {
    if (dirty) return
    if (!identityKey || !route || route !== currentRoute() || document.hidden) {
      clearRead('waiting')
      return
    }
    const captured = {...owner}
    const request = intent
    const token = ++readEpoch.current
    const abort = new AbortController()
    const expiresAt = Date.now()+AGING_VIEW_TTL
    clearDetail()
    activeRead.current = {abort, token, snapshot:null, timer:setTimeout(() => {
      if (readEpoch.current === token) clearRead('expired')
    },AGING_VIEW_TTL)}
    setView({phase:'loading'})
    const fresh = () => readEpoch.current === token && !abort.signal.aborted && isLive(captured) && Date.now()<expiresAt
    ;(async () => {
      try {
        const scope = await agingScope(JSON.parse(identityKey))
        if (!fresh()) return
        if (!scope) { clearRead('held'); return }
        const { data } = await api.agingView({type:request.type,q:request.q,page:request.page,pageSize:request.pageSize},scope,abort.signal)
        if (!fresh()) return
        const report = decodeAgingList(data,scope,request)
        if (!report) { clearRead('invalid'); return }
        const snapshot = {owner:captured, scope, report, expiresAt}
        activeRead.current.snapshot = snapshot
        setView({phase:'ready',snapshot})
      } catch {
        if (fresh()) clearRead('error')
      }
    })()
    return () => {
      if (activeRead.current?.token === token) {
        abort.abort()
        clearTimeout(activeRead.current.timer)
        activeRead.current = null
        ++readEpoch.current
      }
    }
  }, [identityKey,route,refreshKey,intent,dirty,clearRead,clearDetail])

  useEffect(() => {
    const invalidate = () => clearRead('held')
    const visibility = () => { if(document.hidden) invalidate() }
    const check = () => {
      if (activeRead.current && (!liveOwner.current.route || liveOwner.current.route !== currentRoute() ||
          (activeRead.current.snapshot && !isSnapshotLive(activeRead.current.snapshot)))) invalidate()
    }
    window.addEventListener('pagehide',invalidate)
    window.addEventListener('popstate',invalidate)
    window.addEventListener('hashchange',invalidate)
    window.addEventListener('storage',invalidate)
    window.addEventListener('focus',check)
    document.addEventListener('visibilitychange',visibility)
    return () => {
      window.removeEventListener('pagehide',invalidate)
      window.removeEventListener('popstate',invalidate)
      window.removeEventListener('hashchange',invalidate)
      window.removeEventListener('storage',invalidate)
      window.removeEventListener('focus',check)
      document.removeEventListener('visibilitychange',visibility)
      ++readEpoch.current; ++detailEpoch.current
      activeRead.current?.abort.abort()
      if (activeRead.current?.timer) clearTimeout(activeRead.current.timer)
      activeDetail.current?.abort.abort()
    }
  }, [clearRead])

  const change = patch => {
    clearRead(dirty ? 'dirty' : 'loading')
    const next = {...intentRef.current,...patch,seq:intentRef.current.seq+1}
    intentRef.current=next
    setIntent(next)
  }
  const edit = value => {
    draftRef.current=value
    clearRead('dirty')
    setDraft(value); setDirty(true)
  }
  const apply = event => {
    event?.preventDefault()
    const q=draftRef.current.trim()
    if(q.length>200) { clearRead('invalid'); return }
    draftRef.current=q
    setDraft(q); setDirty(false)
    change({q,page:1})
  }

  const snapshot = view.phase==='ready' && !dirty && isSnapshotLive(view.snapshot) ? view.snapshot : null
  const data = snapshot?.report
  const paged = data?.paged
  const tab = intent.type
  const activeSum = tab==='AP' ? data?.apSummary : data?.arSummary

  const openPartnerDrill = async row => {
    if (!snapshot || !isSnapshotLive(snapshot) || !snapshot.report.paged.items.some(x=>x.partnerId===row.partnerId && x.code===row.code)) return
    clearDetail()
    const token=++detailEpoch.current, abort=new AbortController()
    activeDetail.current={token,abort,list:snapshot,selected:row}
    setDetailView({phase:'loading',list:snapshot,selected:row})
    const fresh=()=>detailEpoch.current===token && !abort.signal.aborted && isSnapshotLive(snapshot)
    try {
      const partnerDigest=await agingPartnerDigest(snapshot.scope,row)
      if(!fresh()) return
      const {data:raw}=await api.agingPartnerView(row.partnerId,snapshot.report.classificationDate,snapshot.scope,partnerDigest,abort.signal)
      if(!fresh()) return
      const detail=decodeAgingDetail(raw,snapshot.scope,row,snapshot.report.classificationDate)
      setDetailView({phase:detail?'ready':'error',list:snapshot,selected:row,detail})
    } catch {
      if(fresh()) setDetailView({phase:'error',list:snapshot,selected:row})
    }
  }
  const shownDetail = snapshot && detailView?.list===snapshot && isSnapshotLive(snapshot) ? detailView : null
  const drill = shownDetail?.phase==='ready' ? shownDetail.detail : null
  const requireRead = selected => {
    if (!snapshot || !isSnapshotLive(snapshot) || (selected && activeDetail.current?.selected!==selected))
      throw new Error('Phiên xem không còn khớp. Hãy đọc lại trước khi xuất.')
  }
  const agingConfig = useMemo(() => snapshot ? ({
    title:'Báo cáo tuổi nợ AR + AP toàn tổ chức (tính lại độc lập, không theo bộ lọc)',
    fileNameBase:'MiniReconcile-TuoiNo',
    onExportExcel:() => { requireRead(); return api.exportAgingExcel() },
    onExportPdf:() => { requireRead(); return api.exportAgingPdf() }
  }) : null,[snapshot])
  useVinaPageExport(agingConfig,[agingConfig])
  const exportDetail = async kind => {
    const selected=shownDetail?.selected
    try {
      if(!selected||!drill) return
      requireRead(selected)
      setExportError('')
      if(kind==='pdf') await api.exportPdf({partnerId:drill.partnerId})
      else await api.exportAgingExcel()
    } catch {
      if(activeDetail.current?.selected===selected) setExportError('Chưa xuất được báo cáo gốc. Kiểm tra lại phiên xem.')
    }
  }

  const status = data ? 'Đã đọc đúng phạm vi được chọn.' : dirty || view.phase==='dirty' ? 'Bộ lọc chưa áp dụng. Nhấn Lọc để đọc dữ liệu mới.' :
    view.phase==='loading' ? 'Đang đọc dữ liệu…' : view.phase==='error' || view.phase==='invalid' ?
      'Chưa nhận được dữ liệu khớp yêu cầu. Hãy đọc lại.' : view.phase==='expired' ?
      'Phiên đọc đã hết hiệu lực. Hãy đọc lại.' : 'Chưa xác minh được phiên xem. Hãy đọc lại khi tổ chức và tài khoản đã sẵn sàng.'
  const kpis = [
    ['Phải thu AR (TK 131)',data?.arSummary?.totalBalance,'Quá hạn',data?.arSummary?.overdueTotal,'aging'],
    ['Phải trả AP (TK 331)',data?.apSummary?.totalBalance,'Quá hạn',data?.apSummary?.overdueTotal,'users'],
    ['Nợ quá hạn >90 ngày (AR)',data?.arSummary?.over90,'61–90 ngày',data?.arSummary?.b61_90,'dispute'],
    ['Ước tính dự phòng theo cấu hình',data?.arSummary?.tt48ProvisionTotal,'Không phải xác nhận pháp lý',null,'bar']
  ]

  return <section className="aging-read-workspace" aria-labelledby="aging-read-title">
    <header className="aging-read-header">
      <div><span className="aging-read-kicker">MINI RECONCILE · XEM</span>
        <h1 id="aging-read-title">Tuổi nợ và chứng từ đối tác</h1>
        <p>Ngày phân nhóm tuổi nợ: <strong>{prettyDate(data?.classificationDate)}</strong> · Không phải số dư khóa sổ đã kiểm toán.</p>
      </div>
      <div className="aging-read-status" role="status" aria-live="polite">{!dirty && !data && view.phase === 'loading' ? <ReconcilePending label={status} scene="list" announce={false} /> : status}</div>
    </header>
    <div className="aging-read-controls">
      <div className="aging-read-tabs" aria-label="Hướng công nợ">
        <button type="button" aria-pressed={tab==='AR'} onClick={()=>{if(tab!=='AR')change({type:'AR',page:1})}}>Phải thu AR (131)</button>
        <button type="button" aria-pressed={tab==='AP'} onClick={()=>{if(tab!=='AP')change({type:'AP',page:1})}}>Phải trả AP (331)</button>
      </div>
      <form className="aging-read-filter" onSubmit={apply}>
        <label><span>Tìm mã hoặc tên đối tác</span><input value={draft} maxLength={200} onChange={e=>edit(e.target.value)} /></label>
        <button type="submit" className="btn">Lọc / Đọc lại</button>
      </form>
    </div>
    <p className="aging-read-scope">Tổng quan và phân nhóm dự phòng của toàn tổ chức; bộ lọc chỉ áp dụng cho danh sách đối tác bên dưới.</p>
    <div className="aging-read-kpis">
      {kpis.map(([label,value,sub,subValue,icon])=><div className="aging-read-kpi" key={label}>
        <div><span>{label}</span><Icon name={icon} size={16} /></div><strong>{shownMoney(value)}</strong>
        <small>{sub}{subValue!=null ? ': '+fmtMoney(subValue) : sub!=='Không phải xác nhận pháp lý' ? ': —' : ''}</small>
      </div>)}
    </div>
    <div className="aging-read-charts">
      <div className="aging-read-panel"><h2>Phân bổ tuổi nợ {tab}</h2>{activeSum ? <AgingBars a={activeSum} /> : <p className="muted">Chưa có kết quả được xác minh.</p>}</div>
      <div className="aging-read-panel"><h2>Ước tính dự phòng theo cấu hình (TT48)</h2>
        <div className="table-wrap"><table data-no-row-detail="true">
          <thead><tr><th>Mốc theo cấu hình</th><th className="right">Tỷ lệ</th><th className="right">Giá trị</th><th className="right">Dự phòng</th></tr></thead>
          <tbody>{data?.tt48Tiers.map(t=><tr key={t.tierCode}><td>{t.label}</td><td className="right tnum">{t.ratePct}%</td><td className="right tnum">{fmtMoney(t.exposureAmount)}</td><td className="right tnum">{fmtMoney(t.provisionAmount)}</td></tr>)}
          {!data&&<tr><td colSpan={4}>Chưa có kết quả.</td></tr>}</tbody>
        </table></div>
        <p className="muted">Tỷ lệ theo công thức hiện có, chưa xác minh quy định hiện hành. Không phải khoản trích lập được duyệt.</p>
      </div>
    </div>
    <div className="aging-read-panel aging-read-list">
      <div className="aging-read-list-head"><div><h2>Đối tác · {tab}</h2>
        <p>{data ? (intent.q ? 'Bộ lọc: '+intent.q : 'Không lọc tên hoặc mã') : 'Chỉ hiển thị kết quả đã xác minh.'}</p>
      </div><span>{paged ? paged.totalCount+' đối tác' : '—'}</span></div>
      <div className="table-wrap"><table data-no-row-detail="true">
        <thead><tr><th>Mã ĐT</th><th>Tên đối tác</th><th>Phân loại</th><th className="right">Tổng số dư</th><th className="right">Trong hạn</th>
          <th className="right">0–30N</th><th className="right">31–60N</th><th className="right">61–90N</th><th className="right">&gt;90N</th>
          {tab==='AR'&&<th className="right">Ước tính dự phòng</th>}</tr></thead>
        <tbody>{paged?.items.map(r=><tr key={r.partnerId}><td><button type="button" className="aging-read-code" onClick={()=>openPartnerDrill(r)} aria-label={'Xem đối tác '+r.code}>{r.code}</button></td>
          <td>{r.name}</td><td><Badge text={r.partnerType} css="secondary" /></td>
          {[r.totalBalance,r.current,r.b0_30,r.b31_60,r.b61_90,r.over90].map((v,i)=><td className="right tnum" key={i}>{fmtMoney(v)}</td>)}
          {tab==='AR'&&<td className="right tnum">{fmtMoney(r.tt48Provision)}</td>}</tr>)}
          {(!paged||paged.items.length===0)&&<tr><td colSpan={tab==='AR'?10:9} className="aging-read-empty">{paged?'Không có đối tác khớp bộ lọc.':status}</td></tr>}</tbody>
      </table></div>
      {paged&&<Pager page={paged.page} pageSize={paged.pageSize} totalCount={paged.totalCount} totalPages={paged.totalPages}
        onPage={page=>change({page})} onPageSize={pageSize=>change({pageSize,page:1})}/>}
      <p className="muted">Xuất báo cáo tuổi nợ gốc tính lại toàn tổ chức, gồm AR và AP; không phải tệp của bộ lọc hoặc phiên đọc này.</p>
    </div>
    {shownDetail&&<Drawer title={drill?'Chi tiết tuổi nợ: '+drill.name:'Đối tác '+shownDetail.selected.code}
      subtitle={'Mã '+shownDetail.selected.code+' · Ngày phân nhóm '+prettyDate(data.classificationDate)+(drill?' · Hướng gốc '+drill.direction:'')}
      badge={drill?<Badge text={'Ước tính dự phòng '+fmtMoney(drill.tt48ProvisionTotal)} css={drill.tt48ProvisionTotal>0?'warning':'secondary'}/>:null}
      onClose={clearDetail} footer={<><div className="row">{drill&&<>
        <button type="button" className="btn ghost sm" onClick={()=>exportDetail('pdf')}>In biên bản đối tác (PDF, tính lại)</button>
        <button type="button" className="btn ghost sm" onClick={()=>exportDetail('xlsx')}>Xuất Excel AR + AP toàn tổ chức</button>
      </>}</div><button type="button" className="btn sm" onClick={clearDetail}>Đóng</button></>}>
      {!drill?(shownDetail.phase==='loading'?<ReconcilePending label={'Đang đọc đúng đối tác…'} scene="detail" />:<p role="status" aria-live="polite">{'Không xác minh được chi tiết đối tác. Đóng và chọn lại từ danh sách.'}</p>):<>
        {exportError&&<p role="alert">{exportError}</p>}
        <div className="aging-read-detail-totals">
          <div><span>AR mở</span><strong>{fmtMoney(drill.arBalance)}</strong></div>
          <div><span>AP mở</span><strong>{fmtMoney(drill.apBalance)}</strong></div>
          <div><span>Ước tính dự phòng</span><strong>{fmtMoney(drill.tt48ProvisionTotal)}</strong></div>
        </div>
        <p className="muted">Số dư đầu kỳ có thể dùng mốc quy ước. Nếu chưa có hạn thanh toán, không coi số ngày theo công thức là hạn thực tế.</p>
        {[['AR',drill.arOpenItems],['AP',drill.apOpenItems]].map(([direction,items])=><section key={direction} className="aging-read-detail-items">
          <h3>Chứng từ {direction} chưa tất toán ({items.length})</h3>
          <div className="table-wrap"><table data-no-row-detail="true"><thead><tr><th>Chứng từ</th><th>Ngày CT</th><th>Hạn TT</th><th className="right">Còn lại</th><th>Nhóm tuổi nợ</th>{direction==='AR'&&<th className="right">Ước tính theo cấu hình</th>}</tr></thead>
            <tbody>{items.map((it,i)=><tr key={i}><td>{it.docNo}</td><td>{fmtDate(it.entryDate)}</td><td>{it.dueDate?fmtDate(it.dueDate):'Chưa rõ hạn'}</td><td className="right tnum">{fmtMoney(it.remainingAmount)}</td>
              <td>{it.dueDate?it.bucket+' ('+it.daysOverdue+'N)':'Mốc theo cấu hình'}</td>
              {direction==='AR'&&<td className="right tnum">{it.tt48RatePct}% ({fmtMoney(it.tt48Provision)})</td>}</tr>)}
              {!items.length&&<tr><td colSpan={direction==='AR'?6:5}>Không có chứng từ {direction} mở trong kết quả.</td></tr>}</tbody></table></div>
        </section>)}
      </>}
    </Drawer>}
  </section>
}
