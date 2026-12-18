import React, { useEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDate, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash } from '../components/Ui'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext'

function statusBadgeStyle(status) {
  if (status === 'Confirmed') return 'success'
  if (status === 'Disputed') return 'danger'
  if (status === 'Expired') return 'warning'
  return 'info'
}

function statusViLabel(status) {
  if (status === 'Confirmed') return 'Đã xác nhận khớp'
  if (status === 'Disputed') return 'Đang khiếu nại'
  if (status === 'Expired') return 'Đã hết hạn'
  return 'Đang chờ xác nhận'
}

export function PortalConfirmFullPage() {
  const { token: urlToken } = useParams()
  const nav = useNavigate()

  const [activeTab, setActiveTab] = useState('lines') // lines | sign | directory | audit
  const [tokenInput, setTokenInput] = useState(urlToken || 'PORTAL-GP-202601')
  const [detail, setDetail] = useState(null)
  const [tokensList, setTokensList] = useState([])
  const [tokensQuery, setTokensQuery] = useState('')
  const [statementsList, setStatementsList] = useState([])
  const [issueStmtId, setIssueStmtId] = useState('')
  const [expandedLineId, setExpandedLineId] = useState(null)
  const [flaggedDocs, setFlaggedDocs] = useState([])

  // Sign & OTP state
  const [otp, setOtp] = useState('')
  const [signerName, setSignerName] = useState('')
  const [signerTitle, setSignerTitle] = useState('Kế toán trưởng / Đại diện đối tác')
  const [note, setNote] = useState('')
  const [hasSignature, setHasSignature] = useState(false)
  const [busy, setBusy] = useState(false)
  const [msg, setMsg] = useState(null)

  const canvasRef = useRef(null)
  const drawingRef = useRef(false)

  const loadDirectory = async (q = '') => {
    try {
      const [tRes, sRes] = await Promise.all([
        api.portalTokens(q),
        api.statements({ page: 1, pageSize: 50 })
      ])
      const items = tRes.data?.items || []
      setTokensList(items)
      const stmts = sRes.data?.items || []
      setStatementsList(stmts)
      if (!issueStmtId && stmts.length > 0) setIssueStmtId(String(stmts[0].id))
      return items
    } catch {
      return []
    }
  }

  const loadDetail = async (tok) => {
    if (!tok) return
    setBusy(true)
    try {
      const r = await api.portalWorkspaceDetail(tok)
      setDetail(r.data)
      setExpandedLineId(null)
      setFlaggedDocs([])
      setMsg(null)
    } catch (e) {
      setDetail(null)
      setMsg({ ok: false, text: e.message || 'Không tìm thấy liên kết Portal.' })
    } finally {
      setBusy(false)
    }
  }

  useEffect(() => {
    loadDirectory()
  }, [])

  useEffect(() => {
    const active = urlToken || tokenInput
    setTokenInput(active)
    loadDetail(active)
  }, [urlToken])

  // Whiteboard Signature Canvas handlers (black ink on white board)
  const getCanvasPos = (e) => {
    const c = canvasRef.current
    if (!c) return { x: 0, y: 0 }
    const rect = c.getBoundingClientRect()
    const pt = e.touches ? e.touches[0] : e
    return {
      x: ((pt.clientX - rect.left) / rect.width) * c.width,
      y: ((pt.clientY - rect.top) / rect.height) * c.height
    }
  }

  const onSigStart = (e) => {
    const c = canvasRef.current
    if (!c) return
    const ctx = c.getContext('2d')
    const { x, y } = getCanvasPos(e)
    drawingRef.current = true
    ctx.strokeStyle = '#0f172a'
    ctx.lineWidth = 2.4
    ctx.lineCap = 'round'
    ctx.lineJoin = 'round'
    ctx.beginPath()
    ctx.moveTo(x, y)
    setHasSignature(true)
  }

  const onSigMove = (e) => {
    if (!drawingRef.current) return
    const c = canvasRef.current
    if (!c) return
    const ctx = c.getContext('2d')
    const { x, y } = getCanvasPos(e)
    ctx.lineTo(x, y)
    ctx.stroke()
  }

  const onSigEnd = () => {
    drawingRef.current = false
  }

  const clearSignature = () => {
    const c = canvasRef.current
    if (!c) return
    const ctx = c.getContext('2d')
    ctx.clearRect(0, 0, c.width, c.height)
    setHasSignature(false)
  }

  const toggleFlagDoc = (docNo) => {
    setFlaggedDocs(prev => prev.includes(docNo) ? prev.filter(x => x !== docNo) : [...prev, docNo])
  }

  const submitPortal = async (confirmFlag) => {
    if (!detail?.portal) return
    if (!otp.trim()) {
      setMsg({ ok: false, text: 'Vui lòng nhập mã OTP 6 chữ số để hoàn tất xác thực.' })
      return
    }
    setBusy(true)
    try {
      const parts = []
      if (signerName.trim()) parts.push(`Người ký: ${signerName.trim()} (${signerTitle.trim() || 'Đại diện'})`)
      if (hasSignature) parts.push('[Đã ký tay điện tử trên Portal]')
      if (flaggedDocs.length > 0) parts.push(`Chứng từ nghi lệch: ${flaggedDocs.join(', ')}`)
      if (note.trim()) parts.push(note.trim())

      const r = await api.respondPortal(detail.portal.token, {
        otpCode: otp.trim(),
        confirm: confirmFlag,
        disputeNote: parts.join(' · ')
      })
      setMsg({ ok: true, text: r.data.msg })
      await loadDetail(detail.portal.token)
      await loadDirectory(tokensQuery)
    } catch (e) {
      setMsg({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const handleIssueNewPortal = async () => {
    if (!issueStmtId) return
    setBusy(true)
    try {
      const r = await api.issuePortalToken(Number(issueStmtId), 'recon_ops')
      const created = r.data?.data
      setMsg({ ok: true, text: r.data?.msg || 'Đã cấp Link OTP Portal mới.' })
      await loadDirectory(tokensQuery)
      if (created?.token) {
        setOtp(created.otpCode || '')
        nav(`/portal/${encodeURIComponent(created.token)}`)
        setActiveTab('lines')
      }
    } catch (e) {
      setMsg({ ok: false, text: e.message })
    } finally {
      setBusy(false)
    }
  }

  const copyPortalLink = async (tok) => {
    const fullUrl = `${window.location.origin}/portal/${encodeURIComponent(tok)}`
    try {
      await navigator.clipboard.writeText(fullUrl)
      setMsg({ ok: true, text: `Đã sao chép link Zero-Login Portal: ${fullUrl}` })
    } catch {
      setMsg({ ok: true, text: `Link Portal: ${fullUrl}` })
    }
  }

  const view = detail?.portal || null
  const runningLines = detail?.runningLines || []
  const disputes = detail?.disputes || []
  const auditLogs = detail?.auditLogs || []

  const portalExport = useMemo(() => ({
    title: view?.statementNo ? `Cổng OTP Đối tác · ${view.statementNo}` : 'Cổng Xác nhận Công nợ Đối tác (Zero-Login OTP)',
    fileNameBase: view?.statementNo ? `MiniReconcile-Portal-${view.statementNo}` : 'MiniReconcile-Portal-OTP',
    onExportExcel: () => api.exportTableExcel({
      title: view?.statementNo ? `Đối soát Công nợ ${view.statementNo}` : 'Cổng Xác nhận Công nợ Đối tác',
      fileName: `${view?.statementNo || 'MiniReconcile-Portal'}.xlsx`,
      headers: ['Ngày CT', 'Số chứng từ', 'Nghiệp vụ', 'Phát sinh Nợ (VND)', 'Phát sinh Có (VND)', 'Số dư lũy kế (VND)', 'Hạn TT', 'Diễn giải'],
      rows: runningLines.map(l => [
        fmtDate(l.entryDate), l.docNo, l.typeText, l.debit || 0, l.credit || 0, l.runningBalance || 0, fmtDate(l.dueDate), l.note || ''
      ])
    }),
    onExportPdf: () => view?.statementId
      ? api.exportConfirmationLetterPdf({ statementId: view.statementId })
      : api.exportTablePdf({
          title: 'CỔNG XÁC NHẬN CÔNG NỢ ĐỐI TÁC',
          fileName: 'MiniReconcile-Portal.pdf',
          headers: ['Ngày CT', 'Số chứng từ', 'Nghiệp vụ', 'Số tiền', 'Số dư lũy kế', 'Diễn giải'],
          rows: []
        })
  }), [view, runningLines])
  useVinaPageExport(portalExport, [portalExport])

  return (
    <div data-no-row-detail="true">
      <Flash msg={msg} />

      {/* Top Breadcrumb & Quick Switch Bar */}
      <div className="card" style={{ marginBottom: 14 }}>
        <div className="card-header" style={{ flexWrap: 'wrap', gap: 12 }}>
          <div>
            <div className="muted" style={{ fontSize: 12, marginBottom: 4 }}>
              <Link to="/statements" style={{ color: 'var(--brand)', fontWeight: 600 }}>Bảng đối soát định kỳ</Link>
              <span> / </span>
              <span>Cổng Xác nhận Công nợ Đối tác (Zero-Login OTP Portal)</span>
              {view?.statementNo && <><span> / </span><strong className="mono">{view.statementNo}</strong></>}
            </div>
            <h1 className="card-title" style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
              <span>Cổng Xác nhận Công nợ Đối tác Không Cần Đăng nhập (Zero-Login OTP Portal)</span>
              {view && <Badge text={statusViLabel(view.tokenStatus)} css={statusBadgeStyle(view.tokenStatus)} />}
            </h1>
            <div className="muted" style={{ marginTop: 4 }}>
              Màn hình toàn trang chuyên sâu: Đối chiếu từng dòng chứng từ &amp; số dư lũy kế · Ký tay điện tử + OTP 6 số · Quản trị toàn bộ Link OTP đã cấp · Truy vết Audit &amp; Tranh chấp.
            </div>
          </div>

          <div className="row" style={{ flexWrap: 'wrap', gap: 6 }}>
            {view?.statementId && (
              <Link to={`/statements/${view.statementId}`} className="btn ghost sm">
                Mở Bảng Đối soát Gốc →
              </Link>
            )}
            {detail?.partnerId > 0 && (
              <Link to={`/partners/${detail.partnerId}`} className="btn ghost sm">
                Hồ sơ Đối tác →
              </Link>
            )}
            {view?.statementId && (
              <button type="button" className="btn sm" onClick={() => api.exportConfirmationLetterPdf({ statementId: view.statementId })}>
                Xem &amp; Tải Thư Xác nhận A4 (PDF)
              </button>
            )}
            {view?.token && (
              <button type="button" className="btn ghost sm" onClick={() => copyPortalLink(view.token)}>
                Sao chép Link Portal
              </button>
            )}
          </div>
        </div>

        {/* Token lookup & quick switch */}
        <div className="filter-bar" style={{ marginTop: 10, alignItems: 'flex-end', flexWrap: 'wrap', gap: 10 }}>
          <div className="f-item" style={{ minWidth: 260, flex: '1 1 260px', maxWidth: 380 }}>
            <label>Mã Token xác nhận Portal đang mở</label>
            <input value={tokenInput} onChange={e => setTokenInput(e.target.value)} placeholder="VD: PORTAL-GP-202601" />
          </div>
          <button type="button" className="btn sm" disabled={busy} onClick={() => nav(`/portal/${encodeURIComponent(tokenInput.trim())}`)}>
            {busy ? 'Đang tải...' : 'Mở hồ sơ Portal'}
          </button>
          <div className="row" style={{ flexWrap: 'wrap', gap: 6 }}>
            {(tokensList.length > 0 ? tokensList.slice(0, 4) : [
              { token: 'PORTAL-GP-202601', partnerCode: 'GP', otpCode: '482910' },
              { token: 'PORTAL-GHTK-202601', partnerCode: 'GHTK', otpCode: '739150' }
            ]).map(t => (
              <button
                key={t.token}
                type="button"
                className={`btn xs ${view?.token === t.token ? '' : 'ghost'}`}
                onClick={() => {
                  nav(`/portal/${encodeURIComponent(t.token)}`)
                  if (t.otpCode) setOtp(t.otpCode)
                }}
              >
                {t.partnerCode || t.statementNo}: {t.token}
              </button>
            ))}
          </div>
        </div>
      </div>

      {/* KPI Strip */}
      {view && (
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 12, marginBottom: 14 }}>
          <div className="card" style={{ marginBottom: 0, borderLeft: '4px solid #64748b' }}>
            <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, textTransform: 'uppercase' }}>Dư công nợ đầu kỳ</div>
            <div className="tnum" style={{ fontSize: 21, fontWeight: 800, marginTop: 4 }}>{fmtMoney(view.openingBalance)}</div>
            <div className="muted" style={{ fontSize: 12 }}>Kỳ: {fmtDate(view.fromDate)} → {fmtDate(view.toDate)}</div>
          </div>
          <div className="card" style={{ marginBottom: 0, borderLeft: '4px solid #0284c7' }}>
            <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, textTransform: 'uppercase' }}>Tổng phát sinh Nợ (Hóa đơn / Bán hàng)</div>
            <div className="tnum" style={{ fontSize: 21, fontWeight: 800, marginTop: 4, color: '#0369a1' }}>{fmtMoney(view.totalDebit)}</div>
            <div className="muted" style={{ fontSize: 12 }}>{runningLines.filter(x => x.debit > 0).length} chứng từ ghi Nợ</div>
          </div>
          <div className="card" style={{ marginBottom: 0, borderLeft: '4px solid #059669' }}>
            <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, textTransform: 'uppercase' }}>Tổng phát sinh Có (Thanh toán / Cấn trừ)</div>
            <div className="tnum" style={{ fontSize: 21, fontWeight: 800, marginTop: 4, color: '#047857' }}>{fmtMoney(view.totalCredit)}</div>
            <div className="muted" style={{ fontSize: 12 }}>{runningLines.filter(x => x.credit > 0).length} chứng từ thanh toán / giảm trừ</div>
          </div>
          <div className="card" style={{ marginBottom: 0, borderLeft: '4px solid var(--brand)' }}>
            <div className="muted" style={{ fontSize: 11.5, fontWeight: 700, textTransform: 'uppercase' }}>Số dư cuối kỳ cần xác nhận</div>
            <div className="tnum" style={{ fontSize: 22, fontWeight: 800, marginTop: 4, color: 'var(--brand)' }}>{fmtMoney(view.closingBalance)}</div>
            <div className="muted" style={{ fontSize: 12 }}>Hiệu lực link đến: {fmtDateTime(view.expiresAt)}</div>
          </div>
        </div>
      )}

      {/* 4 Full-Page Navigation Tabs */}
      <div className="card" style={{ padding: '10px 14px', marginBottom: 14 }}>
        <div className="row" style={{ flexWrap: 'wrap', gap: 8 }}>
          <button type="button" className={`btn sm ${activeTab === 'lines' ? '' : 'ghost'}`} onClick={() => setActiveTab('lines')}>
            1. Chi tiết Chứng từ &amp; Số dư lũy kế ({runningLines.length})
          </button>
          <button type="button" className={`btn sm ${activeTab === 'sign' ? '' : 'ghost'}`} onClick={() => setActiveTab('sign')}>
            2. Xác nhận OTP 6 số, Ký tay &amp; Khiếu nại {flaggedDocs.length > 0 ? `(${flaggedDocs.length} dòng lệch)` : ''}
          </button>
          <button type="button" className={`btn sm ${activeTab === 'directory' ? '' : 'ghost'}`} onClick={() => { setActiveTab('directory'); loadDirectory(tokensQuery) }}>
            3. Quản lý toàn bộ Link OTP Portal ({tokensList.length})
          </button>
          <button type="button" className={`btn sm ${activeTab === 'audit' ? '' : 'ghost'}`} onClick={() => setActiveTab('audit')}>
            4. Hồ sơ Đối tác, Tranh chấp ({disputes.length}) &amp; Nhật ký Audit ({auditLogs.length})
          </button>
        </div>
      </div>

      {/* TAB 1: Full Ledger Lines with Running Balance & Inline Expandable Voucher Detail (ZERO Popup!) */}
      {activeTab === 'lines' && view && (
        <div className="card">
          <div className="card-header" style={{ flexWrap: 'wrap', gap: 10 }}>
            <div>
              <h2 className="card-title">Bảng kê Chi tiết Chứng từ Đối soát ({view.statementNo})</h2>
              <div className="muted">
                Đối tác: <strong>{view.partnerCode} — {view.partnerName}</strong> (MST: {detail?.partnerTaxCode || '—'}) · Bấm vào từng dòng để mở rộng chi tiết chứng từ ngay tại chỗ hoặc tích chọn dòng có chênh lệch.
              </div>
            </div>
            <div className="row" style={{ gap: 8 }}>
              {flaggedDocs.length > 0 && (
                <button type="button" className="btn danger sm" onClick={() => setActiveTab('sign')}>
                  Chuyển {flaggedDocs.length} dòng lệch sang tab Khiếu nại →
                </button>
              )}
              <button type="button" className="btn sm" onClick={() => setActiveTab('sign')}>
                Sang bước Ký xác nhận OTP →
              </button>
            </div>
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th style={{ width: 42 }}>Lệch?</th>
                  <th>Ngày CT</th>
                  <th>Số chứng từ</th>
                  <th>Nghiệp vụ</th>
                  <th className="right">Phát sinh Nợ</th>
                  <th className="right">Phát sinh Có</th>
                  <th className="right">Số dư lũy kế</th>
                  <th>Hạn thanh toán</th>
                  <th>Diễn giải</th>
                  <th>Chi tiết</th>
                </tr>
              </thead>
              <tbody>
                <tr style={{ background: '#f8fafc', fontWeight: 600 }}>
                  <td>—</td>
                  <td>{fmtDate(view.fromDate)}</td>
                  <td className="mono">DU-DAU-KY</td>
                  <td>Số dư công nợ đầu kỳ</td>
                  <td className="right tnum">—</td>
                  <td className="right tnum">—</td>
                  <td className="right tnum">{fmtMoney(view.openingBalance)}</td>
                  <td>—</td>
                  <td className="muted">Chuyển sang từ kỳ đối soát trước</td>
                  <td>—</td>
                </tr>
                {runningLines.map(l => {
                  const isOpen = expandedLineId === l.id
                  const isFlagged = flaggedDocs.includes(l.docNo)
                  return (
                    <React.Fragment key={l.id}>
                      <tr
                        onClick={() => setExpandedLineId(isOpen ? null : l.id)}
                        style={{ cursor: 'pointer', background: isFlagged ? '#fef2f2' : isOpen ? '#f0fdf4' : undefined }}
                      >
                        <td onClick={e => e.stopPropagation()}>
                          <input
                            type="checkbox"
                            checked={isFlagged}
                            onChange={() => toggleFlagDoc(l.docNo)}
                            title="Đánh dấu dòng chứng từ này có chênh lệch để lập khiếu nại"
                          />
                        </td>
                        <td>{fmtDate(l.entryDate)}</td>
                        <td className="mono" style={{ fontWeight: 700, color: 'var(--brand)' }}>{l.docNo}</td>
                        <td>{l.typeText}</td>
                        <td className="right tnum" style={{ color: l.debit > 0 ? '#0369a1' : '#94a3b8', fontWeight: l.debit > 0 ? 700 : 400 }}>
                          {l.debit > 0 ? fmtMoney(l.debit) : '—'}
                        </td>
                        <td className="right tnum" style={{ color: l.credit > 0 ? '#047857' : '#94a3b8', fontWeight: l.credit > 0 ? 700 : 400 }}>
                          {l.credit > 0 ? fmtMoney(l.credit) : '—'}
                        </td>
                        <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(l.runningBalance)}</td>
                        <td>{fmtDate(l.dueDate)}</td>
                        <td className="muted">{l.note || '—'}</td>
                        <td>
                          <button type="button" className="btn ghost xs" onClick={e => { e.stopPropagation(); setExpandedLineId(isOpen ? null : l.id) }}>
                            {isOpen ? 'Thu gọn ▴' : 'Xem đủ ▾'}
                          </button>
                        </td>
                      </tr>
                      {isOpen && (
                        <tr style={{ background: '#f8fafc' }}>
                          <td colSpan={10} style={{ padding: '14px 18px' }}>
                            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 10 }}>
                              <div><div className="muted" style={{ fontSize: 11 }}>Mã dòng sổ cái</div><div className="mono">#{l.id} · {l.docNo}</div></div>
                              <div><div className="muted" style={{ fontSize: 11 }}>Loại hạch toán</div><div><strong>{l.typeText}</strong> ({l.signed >= 0 ? 'Ghi Nợ (+)' : 'Ghi Có (−)'})</div></div>
                              <div><div className="muted" style={{ fontSize: 11 }}>Giá trị chứng từ</div><div className="tnum"><strong>{fmtMoney(l.amount)}</strong></div></div>
                              <div><div className="muted" style={{ fontSize: 11 }}>Số dư sau chứng từ</div><div className="tnum" style={{ color: 'var(--brand)', fontWeight: 700 }}>{fmtMoney(l.runningBalance)}</div></div>
                              <div><div className="muted" style={{ fontSize: 11 }}>Ngày hạch toán / Hạn TT</div><div>{fmtDate(l.entryDate)} · Hạn: {fmtDate(l.dueDate)}</div></div>
                              <div><div className="muted" style={{ fontSize: 11 }}>Diễn giải chi tiết</div><div>{l.note || 'Không có ghi chú bổ sung'}</div></div>
                            </div>
                            <div className="row" style={{ marginTop: 10, gap: 8 }}>
                              <button type="button" className={`btn xs ${isFlagged ? 'danger' : 'ghost'}`} onClick={() => toggleFlagDoc(l.docNo)}>
                                {isFlagged ? 'Bỏ đánh dấu lệch' : 'Đánh dấu dòng này bị lệch'}
                              </button>
                              <Link to={`/statements/${view.statementId}`} className="btn ghost xs">Mở Bảng Đối soát đầy đủ →</Link>
                            </div>
                          </td>
                        </tr>
                      )}
                    </React.Fragment>
                  )
                })}
                <tr style={{ background: '#ecfdf5', fontWeight: 800 }}>
                  <td>—</td>
                  <td>{fmtDate(view.toDate)}</td>
                  <td className="mono">TONG-CONG</td>
                  <td>Cộng phát sinh &amp; Số dư cuối kỳ</td>
                  <td className="right tnum" style={{ color: '#0369a1' }}>{fmtMoney(view.totalDebit)}</td>
                  <td className="right tnum" style={{ color: '#047857' }}>{fmtMoney(view.totalCredit)}</td>
                  <td className="right tnum" style={{ color: 'var(--brand)', fontSize: 14 }}>{fmtMoney(view.closingBalance)}</td>
                  <td colSpan={3} className="muted">Trạng thái bảng: {view.statementStatusText}</td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* TAB 2: OTP 6-Digit + Whiteboard Electronic Signature + Dispute Submission */}
      {activeTab === 'sign' && view && (
        <div className="card">
          <div className="card-header">
            <div>
              <h2 className="card-title">Xác nhận Số dư Công nợ bằng OTP 6 số &amp; Chữ ký Tay Điện tử</h2>
              <div className="muted">
                Số dư xác nhận: <strong style={{ color: 'var(--brand)' }}>{fmtMoney(view.closingBalance)}</strong> · Bảng <strong className="mono">{view.statementNo}</strong> ({view.partnerName})
              </div>
            </div>
            <Badge text={statusViLabel(view.tokenStatus)} css={statusBadgeStyle(view.tokenStatus)} />
          </div>

          {view.tokenStatus === 'Active' ? (
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(340px, 1fr))', gap: 18 }}>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                <Field label="Họ và tên người đại diện xác nhận *">
                  <input value={signerName} onChange={e => setSignerName(e.target.value)} placeholder="VD: Nguyễn Minh Anh" />
                </Field>
                <Field label="Chức vụ / Bộ phận">
                  <input value={signerTitle} onChange={e => setSignerTitle(e.target.value)} placeholder="Kế toán trưởng / Giám đốc tài chính" />
                </Field>
                <Field label={`Mã OTP 6 chữ số * ${detail?.otpHint ? `(Gợi ý môi trường test: ${detail.otpHint})` : ''}`}>
                  <div className="row" style={{ gap: 8 }}>
                    <input value={otp} onChange={e => setOtp(e.target.value)} placeholder="Nhập 6 số OTP" maxLength={6} style={{ flex: 1, fontFamily: 'monospace', fontSize: 16, letterSpacing: '0.2em' }} />
                    {detail?.otpHint && (
                      <button type="button" className="btn ghost sm" onClick={() => setOtp(detail.otpHint)}>
                        Điền OTP mẫu
                      </button>
                    )}
                  </div>
                </Field>
                {flaggedDocs.length > 0 && (
                  <div className="flash err" style={{ marginBottom: 0 }}>
                    Đã đánh dấu {flaggedDocs.length} chứng từ nghi lệch: <strong>{flaggedDocs.join(', ')}</strong>
                  </div>
                )}
                <Field label="Ghi chú xác nhận / Chi tiết nội dung khiếu nại chênh lệch">
                  <textarea
                    rows={4}
                    value={note}
                    onChange={e => setNote(e.target.value)}
                    placeholder="Nhập chi tiết nếu số dư có chênh lệch, thiếu chứng từ hoặc yêu cầu đối chiếu lại..."
                    style={{ width: '100%', padding: 10, borderRadius: 8, border: '1px solid #cbd5e1', fontFamily: 'inherit' }}
                  />
                </Field>
              </div>

              {/* Whiteboard Hand-Drawn Electronic Signature Pad */}
              <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <label style={{ fontWeight: 700, fontSize: 13 }}>Bảng trắng Ký tay Điện tử (Vẽ bằng chuột hoặc cảm ứng — mực đen)</label>
                  <button type="button" className="btn ghost xs" onClick={clearSignature}>Xóa ký lại</button>
                </div>
                <div style={{ background: '#ffffff', border: '2px dashed #94a3b8', borderRadius: 12, overflow: 'hidden', touchAction: 'none' }}>
                  <canvas
                    ref={canvasRef}
                    width={560}
                    height={200}
                    style={{ width: '100%', height: 200, display: 'block', background: '#ffffff', cursor: 'crosshair' }}
                    onMouseDown={onSigStart}
                    onMouseMove={onSigMove}
                    onMouseUp={onSigEnd}
                    onMouseLeave={onSigEnd}
                    onTouchStart={onSigStart}
                    onTouchMove={onSigMove}
                    onTouchEnd={onSigEnd}
                  />
                </div>
                <div className="muted" style={{ fontSize: 12 }}>
                  Trạng thái chữ ký: <strong>{hasSignature ? 'Đã vẽ chữ ký điện tử (mực đen)' : 'Chưa vẽ chữ ký (tùy chọn bổ sung cho biên bản)'}</strong>
                </div>
                <div className="row" style={{ gap: 10, marginTop: 6, flexWrap: 'wrap' }}>
                  <button type="button" className="btn success" disabled={busy} onClick={() => submitPortal(true)}>
                    {busy ? 'Đang gửi...' : '✓ Xác nhận Khớp Số dư Công nợ'}
                  </button>
                  <button type="button" className="btn danger" disabled={busy} onClick={() => submitPortal(false)}>
                    ! Báo Lệch &amp; Tạo Phiếu Khiếu nại
                  </button>
                </div>
              </div>
            </div>
          ) : (
            <div className="card" style={{ background: '#ecfdf5', borderColor: '#a7f3d0', marginBottom: 0 }}>
              <h3 style={{ marginTop: 0, color: '#065f46' }}>Phản hồi đối tác đã được khóa &amp; ghi nhận vĩnh viễn</h3>
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 10 }}>
                <div><div className="muted">Trạng thái cuối cùng</div><div><strong>{statusViLabel(view.tokenStatus)}</strong></div></div>
                <div><div className="muted">Thời điểm phản hồi</div><div><strong>{fmtDateTime(view.confirmedAt)}</strong></div></div>
                <div><div className="muted">IP ghi nhận</div><div className="mono">{detail?.clientIp || 'portal-web'}</div></div>
                <div><div className="muted">Ghi chú / Biên bản</div><div>{view.disputeNote || 'Khớp 100% số dư công nợ.'}</div></div>
              </div>
            </div>
          )}
        </div>
      )}

      {/* TAB 3: Full Directory of All Issued OTP Portal Tokens + Issue New Link */}
      {activeTab === 'directory' && (
        <div className="card">
          <div className="card-header" style={{ flexWrap: 'wrap', gap: 12 }}>
            <div>
              <h2 className="card-title">Quản lý Toàn bộ Link OTP Portal Đã Cấp cho Đối tác</h2>
              <div className="muted">Theo dõi đầy đủ trạng thái mở xem, thời hạn hiệu lực, mã OTP và chuyển trực tiếp sang màn hình chi tiết từng phiếu Portal.</div>
            </div>
            <div className="row" style={{ flexWrap: 'wrap', gap: 8 }}>
              <select value={issueStmtId} onChange={e => setIssueStmtId(e.target.value)} style={{ minWidth: 220 }}>
                <option value="">— Chọn bảng đối soát —</option>
                {statementsList.map(s => (
                  <option key={s.id} value={s.id}>{s.no} — {s.partner || s.partnerName || ''} ({fmtMoney(s.closingBalance)})</option>
                ))}
              </select>
              <button type="button" className="btn sm" disabled={busy || !issueStmtId} onClick={handleIssueNewPortal}>
                + Cấp Link OTP Portal mới
              </button>
            </div>
          </div>

          <div className="filter-bar" style={{ marginBottom: 12 }}>
            <input
              value={tokensQuery}
              onChange={e => setTokensQuery(e.target.value)}
              placeholder="Tìm theo mã Token, số bảng đối soát, tên đối tác..."
              style={{ maxWidth: 340 }}
            />
            <button type="button" className="btn ghost sm" onClick={() => loadDirectory(tokensQuery)}>Tìm kiếm</button>
          </div>

          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã Token Portal</th>
                  <th>Bảng đối soát</th>
                  <th>Đối tác</th>
                  <th className="right">Số dư cuối kỳ</th>
                  <th>Mã OTP</th>
                  <th>Trạng thái</th>
                  <th>Đã xem lúc</th>
                  <th>Hết hạn</th>
                  <th>Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {tokensList.map(t => (
                  <tr key={t.id} style={{ background: view?.token === t.token ? '#ecfdf5' : undefined }}>
                    <td className="mono" style={{ fontWeight: 700 }}>{t.token}</td>
                    <td><Link to={`/statements/${t.statementId}`} className="mono" style={{ color: 'var(--brand)', fontWeight: 700 }}>{t.statementNo}</Link></td>
                    <td><strong>{t.partnerCode}</strong> — {t.partnerName}</td>
                    <td className="right tnum" style={{ fontWeight: 700 }}>{fmtMoney(t.closingBalance)}</td>
                    <td className="mono">{t.otpCode}</td>
                    <td><Badge text={statusViLabel(t.status)} css={statusBadgeStyle(t.status)} /></td>
                    <td className="muted">{t.viewedAt ? fmtDateTime(t.viewedAt) : 'Chưa mở'}</td>
                    <td className="muted">{fmtDateTime(t.expiresAt)}</td>
                    <td>
                      <div className="row" style={{ gap: 6 }}>
                        <button type="button" className="btn xs" onClick={() => { nav(`/portal/${encodeURIComponent(t.token)}`); setActiveTab('lines') }}>
                          Mở chi tiết
                        </button>
                        <button type="button" className="btn ghost xs" onClick={() => copyPortalLink(t.token)}>
                          Copy link
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
                {tokensList.length === 0 && (
                  <tr><td colSpan={9} className="muted" style={{ textAlign: 'center', padding: 20 }}>Chưa có liên kết OTP Portal nào. Chọn bảng đối soát ở trên và bấm "+ Cấp Link OTP Portal mới".</td></tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* TAB 4: Legal Partner Profile, Related Disputes & Portal Change Log */}
      {activeTab === 'audit' && view && (
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(360px, 1fr))', gap: 14 }}>
          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h2 className="card-title">Thông tin Pháp lý Hai bên &amp; Chính sách Tín dụng</h2>
              {detail?.partnerId > 0 && <Link to={`/partners/${detail.partnerId}`} className="btn ghost xs">Mở Hồ sơ Đối tác →</Link>}
            </div>
            <div className="dl">
              <div className="dl-item"><span className="k">Đơn vị phát hành</span><span className="v"><strong>{view.orgName}</strong> (MST: {view.orgTaxCode || '—'})</span></div>
              <div className="dl-item"><span className="k">Đối tác xác nhận</span><span className="v"><strong>{view.partnerCode} — {view.partnerName}</strong></span></div>
              <div className="dl-item"><span className="k">MST / Phân loại đối tác</span><span className="v">{detail?.partnerTaxCode || '—'} · {detail?.partnerType || 'B2B'}</span></div>
              <div className="dl-item"><span className="k">Email &amp; Điện thoại</span><span className="v">{detail?.partnerEmail || '—'} · {detail?.partnerPhone || '—'}</span></div>
              <div className="dl-item"><span className="k">Địa chỉ pháp lý</span><span className="v">{detail?.partnerAddress || '—'}</span></div>
              <div className="dl-item"><span className="k">Hạn mức tín dụng / Kỳ hạn</span><span className="v tnum">{fmtMoney(detail?.partnerCreditLimit)} · Net {detail?.partnerPaymentTermsDays ?? 30} ngày</span></div>
              <div className="dl-item"><span className="k">Mở xem lần đầu / IP</span><span className="v">{view.viewedAt ? fmtDateTime(view.viewedAt) : 'Vừa mở'} · <span className="mono">{detail?.clientIp || '—'}</span></span></div>
            </div>
          </div>

          <div className="card" style={{ marginBottom: 0 }}>
            <div className="card-header">
              <h2 className="card-title">Tranh chấp liên quan ({disputes.length}) &amp; Nhật ký Audit ({auditLogs.length})</h2>
              <Link to="/disputes" className="btn ghost xs">Tất cả Tranh chấp →</Link>
            </div>

            {disputes.length > 0 && (
              <div className="table-wrap" style={{ marginBottom: 14 }}>
                <table>
                  <thead><tr><th>Mã phiếu</th><th>Tiêu đề</th><th className="right">Chênh lệch</th><th>Trạng thái</th><th>Mở</th></tr></thead>
                  <tbody>
                    {disputes.map(d => (
                      <tr key={d.id}>
                        <td className="mono">{d.ticketNo}</td>
                        <td>{d.title}</td>
                        <td className="right tnum">{fmtMoney(d.discrepancyAmount)}</td>
                        <td><Badge text={d.statusText} css="warning" /></td>
                        <td><Link to={`/disputes/${d.id}`} className="btn ghost xs">Chi tiết</Link></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            <div className="table-wrap">
              <table>
                <thead><tr><th>Thời gian</th><th>Hành động</th><th>Người thực hiện</th><th>Chi tiết</th></tr></thead>
                <tbody>
                  {auditLogs.map(a => (
                    <tr key={a.id}>
                      <td className="muted" style={{ whiteSpace: 'nowrap' }}>{fmtDateTime(a.createdAt)}</td>
                      <td className="mono">{a.action}</td>
                      <td>{a.actor}</td>
                      <td>{a.details}</td>
                    </tr>
                  ))}
                  {auditLogs.length === 0 && (
                    <tr><td colSpan={4} className="muted" style={{ textAlign: 'center', padding: 14 }}>Chưa có nhật ký phát sinh thêm cho phiên Portal này.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
