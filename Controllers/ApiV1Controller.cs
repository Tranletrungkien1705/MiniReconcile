using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Models;
using MiniReconcile.Services;

namespace MiniReconcile.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
[Produces("application/json")]
public class ApiV1Controller : ControllerBase
{
    /// <summary>Nhật ký phiếu ghi tài khoản đăng nhập thật cạnh vai do màn hình gửi lên.</summary>
    private string? Who(string? role) => tenant.UserName is not { } who ? role : string.IsNullOrWhiteSpace(role) ? who : $"{role} ({who})";

    private readonly IReconService svc;
    private readonly ICache cache;
    private readonly ITenantContext tenant;
    private readonly IWave23ReconService? _w23;

    public ApiV1Controller(IReconService svc, ICache cache, ITenantContext tenant)
        : this(svc, cache, tenant, null) { }

    [ActivatorUtilitiesConstructor]
    public ApiV1Controller(IReconService svc, ICache cache, ITenantContext tenant, IWave23ReconService? w23)
    {
        this.svc = svc;
        this.cache = cache;
        this.tenant = tenant;
        _w23 = w23;
    }

    private IWave23ReconService W23 => _w23 ?? throw new InvalidOperationException("Wave23 service is not registered.");
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var key = $"recon:dash:{tenant.OrgId}";
        var hit = await cache.GetAsync<DashDto>(key);
        if (hit != null) { Response.Headers["X-Cache"] = "HIT"; return Ok(hit); }
        var d = await svc.DashboardAsync();
        var dto = new DashDto(d.TotalReceivable, d.PartnerCount, d.OverdueCount, d.PendingStatements,
            AgingDto.From(d.Aging), d.Top.Select(t => new TopDto(t.Partner.Id, t.Partner.Name, t.Balance, t.Overdue)).ToList());
        await cache.SetAsync(key, dto, TimeSpan.FromSeconds(30));
        Response.Headers["X-Cache"] = "MISS";
        return Ok(dto);
    }

    [HttpGet("workflow-summary")]
    public async Task<IActionResult> WorkflowSummary()
        => Ok(await svc.GetWorkflowSummaryAsync());

    // ── Partners & Ledger CRUD ──────────────────────────────────────────────
    [HttpGet("partners")]
    public async Task<IActionResult> Partners(
        [FromQuery] string? q = null,
        [FromQuery] string? type = null,
        [FromQuery] string? direction = null,
        [FromQuery] int? page = null,
        [FromQuery] int? pageSize = null)
    {
        var all = (await svc.PartnerBalancesAsync())
            .Where(b => string.IsNullOrWhiteSpace(q)
                || b.Partner.Name.Contains(q!, StringComparison.OrdinalIgnoreCase)
                || b.Partner.Code.Contains(q!, StringComparison.OrdinalIgnoreCase)
                || (b.Partner.TaxCode?.Contains(q!, StringComparison.OrdinalIgnoreCase) ?? false))
            .Where(b => string.IsNullOrWhiteSpace(type) || string.Equals(b.Partner.PartnerType, type, StringComparison.OrdinalIgnoreCase))
            .Where(b => string.IsNullOrWhiteSpace(direction) || string.Equals(b.Partner.Direction.ToString(), direction, StringComparison.OrdinalIgnoreCase))
            .Select(b => new
            {
                b.Partner.Id, b.Partner.Code, b.Partner.Name, b.Partner.PartnerType,
                direction = b.Partner.Direction.ToString(), b.Partner.TaxCode, b.Partner.Phone, b.Partner.Email,
                b.Partner.Address, b.Partner.PaymentTermDays, b.Partner.CreditLimit,
                b.Partner.OpeningBalance, b.Partner.OpeningApBalance, b.Partner.BankAccountNo, b.Partner.BankName,
                b.Partner.Status, balance = b.Balance, overdue = b.Overdue
            }).ToList();

        return page.HasValue ? Ok(ReconService.Paginate(all, page.Value, pageSize ?? 15)) : Ok(all);
    }

    [HttpGet("partners/{id:int}")]
    public async Task<IActionResult> Partner(int id)
    {
        var p = await svc.GetPartnerAsync(id);
        if (p == null) return NotFound(new { error = "Không tìm thấy đối tác." });
        var ledger = await svc.LedgerAsync(id);
        var balance = await svc.BalanceOfAsync(id);
        var aging = await svc.AgingForAsync(id, DateTime.Today);
        return Ok(new
        {
            p.Id, p.Code, p.Name, p.PartnerType, direction = (int)p.Direction, directionText = p.Direction.ToString(),
            p.TaxCode, p.Phone, p.Email, p.Address, p.PaymentTermDays, p.CreditLimit,
            p.OpeningBalance, p.OpeningApBalance, p.BankAccountNo, p.BankName, p.Status, p.ImageUrl, p.VideoUrl, p.PdfUrl,
            balance, aging = AgingDto.From(aging),
            ledger = ledger.Select(e => new
            {
                e.Id, e.EntryDate, e.DocNo, type = (int)e.Type, typeText = Ui.Ledger(e.Type),
                direction = (int)e.Direction, directionText = e.Direction.ToString(),
                e.Amount, signed = e.Signed, e.DueDate, e.Note, e.ChannelCode,
                matchStatus = (int)e.MatchStatus, matchStatusText = Ui.Match(e.MatchStatus).text,
                frozen = e.StatementId != null, e.IsReversal, e.ReversalOfEntryId, e.ApprovedBy
            })
        });
    }

    [HttpPost("partners")]
    public async Task<IActionResult> CreatePartner([FromBody] PartnerReq r)
    {
        var (ok, msg, id) = await svc.CreatePartnerSafeAsync(new Partner
        {
            Name = r.Name ?? "", Code = r.Code ?? "", PartnerType = r.PartnerType ?? "Dealer",
            Direction = (LedgerDirection)r.Direction, TaxCode = r.TaxCode, Phone = r.Phone, Email = r.Email,
            Address = r.Address, PaymentTermDays = r.PaymentTermDays >= 0 ? r.PaymentTermDays : 30,
            CreditLimit = r.CreditLimit, OpeningBalance = r.OpeningBalance, OpeningApBalance = r.OpeningApBalance,
            BankAccountNo = r.BankAccountNo, BankName = r.BankName, Status = r.Status ?? "Active"
        });
        if (!ok) return msg.Contains("tồn tại") ? Conflict(new { error = msg }) : BadRequest(new { error = msg });
        await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return Ok(new { id, msg });
    }

    [HttpPut("partners/{id:int}")]
    public async Task<IActionResult> UpdatePartner(int id, [FromBody] PartnerReq r)
    {
        var (ok, msg) = await svc.UpdatePartnerAsync(id, new Partner
        {
            Name = r.Name ?? "", Code = r.Code ?? "", PartnerType = r.PartnerType ?? "Dealer",
            Direction = (LedgerDirection)r.Direction, TaxCode = r.TaxCode, Phone = r.Phone, Email = r.Email,
            Address = r.Address, PaymentTermDays = r.PaymentTermDays >= 0 ? r.PaymentTermDays : 30,
            CreditLimit = r.CreditLimit, OpeningBalance = r.OpeningBalance, OpeningApBalance = r.OpeningApBalance,
            BankAccountNo = r.BankAccountNo, BankName = r.BankName, Status = r.Status ?? "Active"
        });
        if (!ok) return msg.Contains("tồn tại") ? Conflict(new { error = msg }) : BadRequest(new { error = msg });
        await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return Ok(new { ok, msg });
    }

    /// <summary>Ảnh, video, hồ sơ của đối tác: lưu ở máy chủ để máy nào cũng thấy.</summary>
    [HttpPut("partners/{id:int}/media")]
    public async Task<IActionResult> UpdatePartnerMedia(int id, [FromBody] PartnerMediaReq r)
    {
        var (ok, msg) = await svc.SetPartnerMediaAsync(id, r.ImageUrl, r.VideoUrl, r.PdfUrl);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpDelete("partners/{id:int}")]
    public async Task<IActionResult> DeletePartner(int id)
    {
        var (ok, msg) = await svc.DeletePartnerAsync(id);
        if (!ok) return BadRequest(new { error = msg });
        await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return Ok(new { ok, msg });
    }

    [HttpPost("partners/{id:int}/entries")]
    public async Task<IActionResult> AddEntry(int id, [FromBody] EntryReq r)
    {
        var (ok, msg) = await svc.AddEntryAsync(new LedgerEntry
        {
            PartnerId = id, EntryDate = r.EntryDate == default ? DateTime.Today : r.EntryDate,
            DocNo = r.DocNo ?? "", Type = (LedgerType)r.Type, Direction = (LedgerDirection)r.Direction,
            Amount = r.Amount, DueDate = r.DueDate, Note = r.Note, ChannelCode = r.ChannelCode ?? "ERP"
        });
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpPut("entries/{id:int}")]
    public async Task<IActionResult> UpdateEntry(int id, [FromBody] EntryReq r)
    {
        var (ok, msg) = await svc.UpdateEntryAsync(id, new LedgerEntry
        {
            EntryDate = r.EntryDate, DocNo = r.DocNo ?? "", Type = (LedgerType)r.Type,
            Direction = (LedgerDirection)r.Direction, Amount = r.Amount, DueDate = r.DueDate,
            Note = r.Note, ChannelCode = r.ChannelCode ?? "ERP"
        });
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpDelete("entries/{id:int}")]
    public async Task<IActionResult> DeleteEntry(int id)
    {
        var (ok, msg) = await svc.DeleteEntryAsync(id);
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    // ── Statements ──────────────────────────────────────────────────────────
    [HttpGet("statements")]
    public async Task<IActionResult> Statements(
        [FromQuery] StatementStatus? status = null,
        [FromQuery] string? q = null,
        [FromQuery] int? page = null,
        [FromQuery] int? pageSize = null)
    {
        var all = (await svc.StatementsAsync(status))
            .Where(s => string.IsNullOrWhiteSpace(q)
                || s.No.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (s.Partner?.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
            .Select(s => new
            {
                s.Id, s.No, s.PartnerId, partner = s.Partner?.Name, partnerCode = s.Partner?.Code,
                s.FromDate, s.ToDate, s.OpeningBalance, s.TotalDebit, s.TotalCredit, s.ClosingBalance,
                status = (int)s.Status, statusText = Ui.Stmt(s.Status).text, statusCss = Ui.Stmt(s.Status).css,
                s.ConfirmedAt, s.DisputeNote
            }).ToList();

        return page.HasValue ? Ok(ReconService.Paginate(all, page.Value, pageSize ?? 15)) : Ok(all);
    }

    [HttpGet("statements/{id:int}")]
    public async Task<IActionResult> Statement(int id)
    {
        var s = await svc.GetStatementAsync(id);
        if (s == null) return NotFound(new { error = "Không tìm thấy bảng đối soát." });
        var lines = await svc.StatementLinesAsync(id);
        return Ok(new
        {
            s.Id, s.No, s.PartnerId, partner = s.Partner?.Name, s.FromDate, s.ToDate,
            s.OpeningBalance, s.TotalDebit, s.TotalCredit, s.ClosingBalance,
            status = (int)s.Status, statusText = Ui.Stmt(s.Status).text, s.DisputeNote, s.ConfirmedAt,
            lines = lines.Select(e => new { e.Id, e.EntryDate, e.DocNo, type = (int)e.Type, typeText = Ui.Ledger(e.Type), e.Amount, signed = e.Signed, e.Note })
        });
    }

    [HttpPost("statements")]
    public async Task<IActionResult> CreateStatement([FromBody] StatementReq r)
    {
        var from = r.From is { } f && f != default ? f : DateTime.Today.AddMonths(-1);
        var to = r.To is { } t && t != default ? t : DateTime.Today;
        var (ok, msg, id) = await svc.CreateStatementAsync(r.PartnerId, from, to);
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { id, msg }) : BadRequest(new { error = msg });
    }

    [HttpPost("statements/{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] StmtStatusReq r)
    {
        var (ok, msg) = await svc.SetStatusAsync(id, (StatementStatus)r.Status, r.Note);
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    [HttpDelete("statements/{id:int}")]
    public async Task<IActionResult> DeleteStatement(int id)
    {
        var (ok, msg) = await svc.DeleteStatementAsync(id);
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg }) : BadRequest(new { ok, error = msg });
    }

    // ── AR/AP Aging & TT48/2019 ─────────────────────────────────────────────
    private static string AgingDigest(string value) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private bool IsAgingView(bool opted) => opted || (ControllerContext.HttpContext is not null &&
        Request.Query.TryGetValue("agingView", out var mode) && (mode.Count != 1 || mode[0] != "false"));

    // Scope equality is not a new grant: the pre-existing authenticated endpoint and tenant resolver remain authoritative.
    private async Task<(Guid OrgId, string ActorDigest)?> AgingViewScopeAsync()
    {
        Response.Headers["Cache-Control"] = "private, no-store";
        if (!Request.Query.TryGetValue("agingView", out var flag) || flag.Count != 1 || flag[0] != "true" ||
            User.Identity?.IsAuthenticated != true ||
            (HttpContext.Items.TryGetValue("vc_session_revoked", out var revoked) && revoked is true) ||
            tenant.OrgId == Guid.Empty) return null;
        var ids = User.Claims.Where(x => x.Type == System.Security.Claims.ClaimTypes.NameIdentifier || x.Type == "sub")
            .Select(x => x.Value).Distinct(StringComparer.Ordinal).ToArray();
        if (ids.Length != 1 || string.IsNullOrWhiteSpace(ids[0]) || ids[0] != ids[0].Trim() || ids[0].Length > 256)
            return null;
        var org = tenant.OrgId.ToString("D");
        var actor = AgingDigest($"MiniReconcile.AgingView.v1\n{org}\n{ids[0]}");
        if (!Request.Headers.TryGetValue("X-Reconcile-Aging-Org", out var expectedOrg) ||
            expectedOrg.Count != 1 || expectedOrg[0] != org ||
            !Request.Headers.TryGetValue("X-Reconcile-Aging-Actor", out var expectedActor) ||
            expectedActor.Count != 1 || expectedActor[0] != actor) return null;
        var db = HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        if (db.AgingReadScopeOrgId != tenant.OrgId || !await db.Orgs.AsNoTracking().AnyAsync(o => o.Id == tenant.OrgId && o.IsActive, HttpContext.RequestAborted))
            return null;
        return (tenant.OrgId, actor);
    }

    [HttpGet("aging")]
    public async Task<IActionResult> Aging(
        [FromQuery] string? type = null,
        [FromQuery] string? q = null,
        [FromQuery] DateTime? asOf = null,
        [FromQuery] int? page = null,
        [FromQuery] int? pageSize = null,
        [FromQuery] bool agingView = false)
    {
        var opted = IsAgingView(agingView);
        (Guid OrgId, string ActorDigest)? scope = null;
        if (opted)
        {
            scope = await AgingViewScopeAsync();
            if (scope is null) return Conflict(new { error = "aging-scope-unverified" });
            if ((type is not ("AR" or "AP")) || q is { Length: > 200 } || (q is not null && q != q.Trim()) ||
                page is not > 0 || pageSize is not (15 or 25 or 50) || asOf is not null)
                return BadRequest(new { error = "aging-input-invalid" });
            if (Request.Query.Any(x => x.Value.Count != 1) ||
                Request.Query.Keys.Any(k => k is not ("agingView" or "type" or "q" or "page" or "pageSize")))
                return BadRequest(new { error = "aging-input-invalid" });
        }

        var report = await svc.GetAgingReportAsync(asOf);
        var isAp = string.Equals(type, "AP", StringComparison.OrdinalIgnoreCase);
        var activeRows = (isAp ? report.ApRows : report.ArRows)
            .Where(r => string.IsNullOrWhiteSpace(q)
                || r.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || r.Code.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var payload = new
        {
            asOf = report.AsOf,
            arSummary = report.ArSummary,
            apSummary = report.ApSummary,
            tt48Tiers = report.Tt48Tiers,
            paged = ReconService.Paginate(activeRows, page ?? 1, pageSize ?? 15)
        };
        if (!opted) return Ok(payload);
        return Ok(new
        {
            view = new { kind = "aging-list-v1", orgId = scope!.Value.OrgId, actorDigest = scope.Value.ActorDigest,
                type, q = q ?? "", requestedPage = page, pageSize,
                classificationDate = report.AsOf.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
            report = payload
        });
    }

    [HttpGet("aging/partners/{partnerId:int}")]
    public async Task<IActionResult> PartnerAgingDetail(int partnerId, [FromQuery] DateTime? asOf = null, [FromQuery] bool agingView = false)
    {
        var opted = IsAgingView(agingView);
        if (!opted)
        {
            var legacy = await svc.GetPartnerAgingDetailAsync(partnerId, asOf);
            return legacy == null ? NotFound(new { error = "Không tìm thấy đối tác." }) : Ok(legacy);
        }

        var scope = await AgingViewScopeAsync();
        if (scope is null) return Conflict(new { error = "aging-scope-unverified" });
        if (partnerId <= 0 || asOf is not DateTime day || day != day.Date || day < DateTime.Today.AddDays(-1) || day > DateTime.Today ||
            Request.Query.Any(x => x.Value.Count != 1) || Request.Query.Keys.Any(k => k is not ("agingView" or "asOf")) ||
            !Request.Query.TryGetValue("asOf", out var rawDay) ||
            rawDay[0] != day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ||
            !Request.Headers.TryGetValue("X-Reconcile-Aging-Partner", out var expectedPartner) || expectedPartner.Count != 1)
            return BadRequest(new { error = "aging-input-invalid" });

        var detail = await svc.GetPartnerAgingDetailAsync(partnerId, day);
        if (detail is null || detail.PartnerId != partnerId || string.IsNullOrWhiteSpace(detail.Code) ||
            expectedPartner[0] != AgingDigest($"MiniReconcile.AgingPartner.v1\n{scope.Value.OrgId:D}\n{partnerId.ToString(System.Globalization.CultureInfo.InvariantCulture)}\n{detail.Code}"))
            return Conflict(new { error = "aging-partner-unverified" });

        // Only fields already rendered in the aging drawer; no ledger note or hidden customer fields.
        static object Visible(AgingOpenItemDto x) => new { x.DocNo, x.EntryDate, x.DueDate, x.RemainingAmount,
            x.DaysOverdue, x.Bucket, x.Tt48RatePct, x.Tt48Provision };
        return Ok(new
        {
            view = new { kind = "aging-detail-v1", orgId = scope.Value.OrgId, actorDigest = scope.Value.ActorDigest,
                partnerId, classificationDate = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
            detail = new { detail.PartnerId, detail.Code, detail.Name, detail.PartnerType, detail.Direction,
                detail.ArBalance, detail.ApBalance, detail.Tt48ProvisionTotal,
                arOpenItems = detail.ArOpenItems.Select(Visible), apOpenItems = detail.ApOpenItems.Select(Visible) }
        });
    }

    // ── 3-Way Auto-Matching Workbench & Rules ───────────────────────────────
    [HttpGet("three-way")]
    public async Task<IActionResult> ThreeWayWorkbench() => Ok(await svc.GetThreeWayWorkbenchAsync());

    [HttpPost("three-way/run")]
    public async Task<IActionResult> RunThreeWay([FromBody] RunThreeWayReq? r = null)
    {
        var res = await svc.RunThreeWayMatchAsync(r?.RuleId);
        await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return Ok(res);
    }

    [HttpPost("three-way/manual-match")]
    public async Task<IActionResult> ManualMatch([FromBody] ManualMatchReq r)
    {
        var (ok, msg, groupCode) = await svc.ManualMatchAsync(r.BankLineId, r.PlatformLineId, r.LedgerEntryId, r.Note);
        return ok ? Ok(new { ok, msg, groupCode }) : BadRequest(new { error = msg });
    }

    [HttpPost("three-way/unmatch")]
    public async Task<IActionResult> Unmatch([FromBody] UnmatchReq r)
    {
        var (ok, msg) = await svc.UnmatchGroupAsync(r.GroupCode ?? "");
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpGet("three-way/bank-lines")]
    public async Task<IActionResult> BankLines([FromQuery] ThreeWayMatchStatus? status = null, [FromQuery] string? q = null, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var all = (await svc.BankLinesAsync(status, q)).Select(b => new
        {
            b.Id, b.BankCode, b.AccountNumber, b.TransactionDate, b.ValueDate, b.BankRefNo,
            b.PartnerId, b.PartnerCode, partnerName = b.Partner?.Name ?? b.CounterpartyName,
            b.Description, txDirection = (int)b.TxDirection, b.Amount, b.ParsedDocNo,
            matchStatus = (int)b.MatchStatus, matchStatusText = Ui.Match(b.MatchStatus).text, matchStatusCss = Ui.Match(b.MatchStatus).css,
            b.MatchedGroupCode, b.VarianceAmount
        }).ToList();
        return page.HasValue ? Ok(ReconService.Paginate(all, page.Value, pageSize ?? 15)) : Ok(all);
    }

    [HttpPost("three-way/bank-lines")]
    public async Task<IActionResult> CreateBankLine([FromBody] BankLineReq r)
    {
        var (ok, msg, id) = await svc.CreateBankLineAsync(new BankStatementLine
        {
            BankCode = r.BankCode ?? "VCB", AccountNumber = r.AccountNumber ?? "",
            TransactionDate = r.TransactionDate == default ? DateTime.Today : r.TransactionDate,
            ValueDate = r.ValueDate == default ? DateTime.Today : r.ValueDate,
            BankRefNo = r.BankRefNo ?? "", PartnerId = r.PartnerId, PartnerCode = r.PartnerCode,
            CounterpartyName = r.CounterpartyName, Description = r.Description ?? "",
            TxDirection = (BankTxDirection)r.TxDirection, Amount = r.Amount, ParsedDocNo = r.ParsedDocNo
        });
        return ok ? Ok(new { ok, msg, id }) : BadRequest(new { error = msg });
    }

    [HttpPut("three-way/bank-lines/{id:int}")]
    public async Task<IActionResult> UpdateBankLine(int id, [FromBody] BankLineReq r)
    {
        var (ok, msg) = await svc.UpdateBankLineAsync(id, new BankStatementLine
        {
            BankCode = r.BankCode ?? "VCB", AccountNumber = r.AccountNumber ?? "",
            TransactionDate = r.TransactionDate, ValueDate = r.ValueDate, BankRefNo = r.BankRefNo ?? "",
            PartnerId = r.PartnerId, PartnerCode = r.PartnerCode, CounterpartyName = r.CounterpartyName,
            Description = r.Description ?? "", TxDirection = (BankTxDirection)r.TxDirection,
            Amount = r.Amount, ParsedDocNo = r.ParsedDocNo
        });
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpDelete("three-way/bank-lines/{id:int}")]
    public async Task<IActionResult> DeleteBankLine(int id)
    {
        var (ok, msg) = await svc.DeleteBankLineAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpGet("three-way/platform-lines")]
    public async Task<IActionResult> PlatformLines([FromQuery] ThreeWayMatchStatus? status = null, [FromQuery] string? platform = null, [FromQuery] string? q = null, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var all = (await svc.PlatformLinesAsync(status, platform, q)).Select(p => new
        {
            p.Id, p.SourceType, p.PlatformCode, p.OrderCode, p.TrackingNo, p.PartnerId,
            partnerName = p.Partner?.Name, p.OrderDate, p.SettlementDate,
            p.GrossAmount, p.PlatformFee, p.TaxWithheld, p.NetPayoutAmount, p.BankRefNo,
            matchStatus = (int)p.MatchStatus, matchStatusText = Ui.Match(p.MatchStatus).text, matchStatusCss = Ui.Match(p.MatchStatus).css,
            p.MatchedGroupCode, p.VarianceAmount, p.DiscrepancyReason
        }).ToList();
        return page.HasValue ? Ok(ReconService.Paginate(all, page.Value, pageSize ?? 15)) : Ok(all);
    }

    [HttpPost("three-way/platform-lines")]
    public async Task<IActionResult> CreatePlatformLine([FromBody] PlatformLineReq r)
    {
        var (ok, msg, id) = await svc.CreatePlatformLineAsync(new PlatformCodLine
        {
            SourceType = r.SourceType ?? "Marketplace", PlatformCode = r.PlatformCode ?? "SHOPEE",
            OrderCode = r.OrderCode ?? "", TrackingNo = r.TrackingNo, PartnerId = r.PartnerId,
            OrderDate = r.OrderDate == default ? DateTime.Today : r.OrderDate,
            SettlementDate = r.SettlementDate == default ? DateTime.Today : r.SettlementDate,
            GrossAmount = r.GrossAmount, PlatformFee = r.PlatformFee, TaxWithheld = r.TaxWithheld,
            NetPayoutAmount = r.NetPayoutAmount, BankRefNo = r.BankRefNo, DiscrepancyReason = r.DiscrepancyReason
        });
        return ok ? Ok(new { ok, msg, id }) : BadRequest(new { error = msg });
    }

    [HttpPut("three-way/platform-lines/{id:int}")]
    public async Task<IActionResult> UpdatePlatformLine(int id, [FromBody] PlatformLineReq r)
    {
        var (ok, msg) = await svc.UpdatePlatformLineAsync(id, new PlatformCodLine
        {
            SourceType = r.SourceType ?? "Marketplace", PlatformCode = r.PlatformCode ?? "SHOPEE",
            OrderCode = r.OrderCode ?? "", TrackingNo = r.TrackingNo, PartnerId = r.PartnerId,
            OrderDate = r.OrderDate, SettlementDate = r.SettlementDate,
            GrossAmount = r.GrossAmount, PlatformFee = r.PlatformFee, TaxWithheld = r.TaxWithheld,
            NetPayoutAmount = r.NetPayoutAmount, BankRefNo = r.BankRefNo, DiscrepancyReason = r.DiscrepancyReason
        });
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpDelete("three-way/platform-lines/{id:int}")]
    public async Task<IActionResult> DeletePlatformLine(int id)
    {
        var (ok, msg) = await svc.DeletePlatformLineAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpGet("tolerance-rules")]
    public async Task<IActionResult> ToleranceRules([FromQuery] string? q = null, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var all = (await svc.ToleranceRulesAsync())
            .Where(r => string.IsNullOrWhiteSpace(q) || r.Code.Contains(q, StringComparison.OrdinalIgnoreCase) || r.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return page.HasValue ? Ok(ReconService.Paginate(all, page.Value, pageSize ?? 15)) : Ok(all);
    }

    [HttpPost("tolerance-rules")]
    public async Task<IActionResult> CreateToleranceRule([FromBody] ToleranceRuleReq r)
    {
        var (ok, msg, id) = await svc.CreateToleranceRuleAsync(new MatchingToleranceRule
        {
            Code = r.Code ?? "", Name = r.Name ?? "", Scope = r.Scope ?? "All", Priority = r.Priority,
            MaxAmountToleranceVnd = r.MaxAmountToleranceVnd, MaxPctTolerance = r.MaxPctTolerance,
            DateWindowDays = r.DateWindowDays, AutoWriteOffFeeDiff = r.AutoWriteOffFeeDiff,
            GlAccountCode = r.GlAccountCode ?? "6425", IsActive = r.IsActive
        });
        return ok ? Ok(new { ok, msg, id }) : BadRequest(new { error = msg });
    }

    [HttpPut("tolerance-rules/{id:int}")]
    public async Task<IActionResult> UpdateToleranceRule(int id, [FromBody] ToleranceRuleReq r)
    {
        var (ok, msg) = await svc.UpdateToleranceRuleAsync(id, new MatchingToleranceRule
        {
            Code = r.Code ?? "", Name = r.Name ?? "", Scope = r.Scope ?? "All", Priority = r.Priority,
            MaxAmountToleranceVnd = r.MaxAmountToleranceVnd, MaxPctTolerance = r.MaxPctTolerance,
            DateWindowDays = r.DateWindowDays, AutoWriteOffFeeDiff = r.AutoWriteOffFeeDiff,
            GlAccountCode = r.GlAccountCode ?? "6425", IsActive = r.IsActive
        });
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpDelete("tolerance-rules/{id:int}")]
    public async Task<IActionResult> DeleteToleranceRule(int id)
    {
        var (ok, msg) = await svc.DeleteToleranceRuleAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    // ── Dispute Ticket Workflow ─────────────────────────────────────────────
    [HttpGet("disputes")]
    public async Task<IActionResult> Disputes([FromQuery] DisputeStatus? status = null, [FromQuery] string? q = null, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var all = (await svc.DisputesAsync(status, q)).Select(ToDisputeDto).ToList();
        return page.HasValue ? Ok(ReconService.Paginate(all, page.Value, pageSize ?? 15)) : Ok(all);
    }

    [HttpGet("disputes/{id:int}")]
    public async Task<IActionResult> Dispute(int id)
    {
        var d = await svc.GetDisputeAsync(id);
        return d == null ? NotFound(new { error = "Không tìm thấy phiếu tranh chấp." }) : Ok(ToDisputeDto(d));
    }

    [HttpPost("disputes")]
    public async Task<IActionResult> CreateDispute([FromBody] DisputeReq r)
    {
        var (ok, msg, t) = await svc.CreateDisputeAsync(new DisputeTicket
        {
            TicketNo = r.TicketNo ?? "", Title = r.Title ?? "", PartnerId = r.PartnerId,
            SourceChannel = r.SourceChannel ?? "Shopee", RefDocNo = r.RefDocNo,
            DiscrepancyAmount = r.DiscrepancyAmount, ReasonCode = r.ReasonCode ?? "FEE_DIFF",
            AssignedTo = r.AssignedTo, ResolutionNote = r.ResolutionNote
        });
        return ok ? Ok(new { ok, msg, id = t!.Id, ticket = ToDisputeDto(t) }) : BadRequest(new { error = msg });
    }

    [HttpPut("disputes/{id:int}")]
    public async Task<IActionResult> UpdateDispute(int id, [FromBody] DisputeReq r)
    {
        var (ok, msg, t) = await svc.UpdateDisputeAsync(id, new DisputeTicket
        {
            Title = r.Title ?? "", PartnerId = r.PartnerId, SourceChannel = r.SourceChannel ?? "Shopee",
            RefDocNo = r.RefDocNo, DiscrepancyAmount = r.DiscrepancyAmount,
            ReasonCode = r.ReasonCode ?? "FEE_DIFF", AssignedTo = r.AssignedTo
        });
        return ok ? Ok(new { ok, msg, ticket = ToDisputeDto(t!) }) : BadRequest(new { error = msg });
    }

    [HttpDelete("disputes/{id:int}")]
    public async Task<IActionResult> DeleteDispute(int id)
    {
        var (ok, msg) = await svc.DeleteDisputeAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpPost("disputes/{id:int}/transition")]
    public async Task<IActionResult> TransitionDispute(int id, [FromBody] DisputeTransitionReq r)
    {
        var (ok, msg, t) = await svc.TransitionDisputeAsync(id, (DisputeStatus)r.Status, r.Note, r.WriteOffGlCode, Who(r.Actor));
        return ok ? Ok(new { ok, msg, ticket = ToDisputeDto(t!) }) : BadRequest(new { error = msg });
    }

    [HttpPost("disputes/{id:int}/comments")]
    public async Task<IActionResult> AddDisputeComment(int id, [FromBody] DisputeCommentReq r)
    {
        var (ok, msg, t) = await svc.AddDisputeCommentAsync(id, r.Note ?? "", Who(r.Actor));
        return ok ? Ok(new { ok, msg, ticket = ToDisputeDto(t!) }) : BadRequest(new { error = msg });
    }

    // ── Orgs & Tenant Switcher ──────────────────────────────────────────────
    [HttpGet("orgs")]
    public async Task<IActionResult> Orgs([FromQuery] string? q = null, [FromQuery] int? page = null, [FromQuery] int? pageSize = null)
    {
        var all = (await svc.OrgsAsync())
            .Where(o => string.IsNullOrWhiteSpace(q) || o.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || o.Code.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Select(o => new
            {
                o.Id, o.Code, o.Name, o.TaxCode, o.Address, o.Phone, o.Email,
                o.AccountingStandard, o.DefaultCurrency, o.LegalRepName,
                apiKeyMasked = MaskKey(o.ApiKey), o.IsActive, o.CreatedAt, current = o.Id == tenant.OrgId
            }).ToList();
        return page.HasValue ? Ok(ReconService.Paginate(all, page.Value, pageSize ?? 15)) : Ok(new { currentOrgId = tenant.OrgId, items = all });
    }

    private bool IsAdmin => User.Claims.Any(c => (c.Type is "role" or System.Security.Claims.ClaimTypes.Role) && (c.Value is "Admin" or "SuperAdmin"));

    [HttpPost("orgs")]
    public async Task<IActionResult> CreateOrg([FromBody] OrgReq r)
    {
        if (!IsAdmin) return StatusCode(403, new { error = "Chỉ quản trị viên được quản lý tổ chức." });
        var (ok, msg, org) = await svc.CreateOrgAsync(new Org
        {
            Code = r.Code ?? "", Name = r.Name ?? "", TaxCode = r.TaxCode, Address = r.Address,
            Phone = r.Phone, Email = r.Email, AccountingStandard = r.AccountingStandard ?? "TT200",
            DefaultCurrency = r.DefaultCurrency ?? "VND", LegalRepName = r.LegalRepName
        });
        return ok ? Ok(new { ok, msg, id = org!.Id, apiKeyMasked = MaskKey(org.ApiKey) }) : BadRequest(new { error = msg });
    }

    [HttpPut("orgs/{id:guid}")]
    public async Task<IActionResult> UpdateOrg(Guid id, [FromBody] OrgReq r)
    {
        if (!IsAdmin) return StatusCode(403, new { error = "Chỉ quản trị viên được quản lý tổ chức." });
        var (ok, msg, org) = await svc.UpdateOrgAsync(id, new Org
        {
            Code = r.Code ?? "", Name = r.Name ?? "", TaxCode = r.TaxCode, Address = r.Address,
            Phone = r.Phone, Email = r.Email, AccountingStandard = r.AccountingStandard ?? "TT200",
            DefaultCurrency = r.DefaultCurrency ?? "VND", LegalRepName = r.LegalRepName, IsActive = r.IsActive
        });
        return ok ? Ok(new { ok, msg, id = org!.Id }) : BadRequest(new { error = msg });
    }

    [HttpDelete("orgs/{id:guid}")]
    public async Task<IActionResult> DeleteOrg(Guid id)
    {
        if (!IsAdmin) return StatusCode(403, new { error = "Chỉ quản trị viên được quản lý tổ chức." });
        var (ok, msg) = await svc.DeleteOrgAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpPost("orgs/{id:guid}/switch")]
    public async Task<IActionResult> SwitchOrg(Guid id)
    {
        var org = (await svc.OrgsAsync()).FirstOrDefault(o => o.Id == id);
        if (org == null) return NotFound(new { error = "Không tìm thấy tổ chức." });
        var opts = new CookieOptions { IsEssential = true, HttpOnly = false, SameSite = SameSiteMode.Lax, Path = "/", Expires = DateTimeOffset.UtcNow.AddDays(30) };
        Response.Cookies.Append(TenantContext.CookieName, org.ApiKey, opts);
        Response.Cookies.Append("org_name", org.Name, opts);
        return Ok(new { ok = true, msg = $"Đã chuyển sang {org.Name}.", orgId = org.Id, orgName = org.Name });
    }

    [HttpPost("orgs/{id:guid}/rotate-key")]
    public async Task<IActionResult> RotateOrgKey(Guid id)
    {
        if (!IsAdmin) return StatusCode(403, new { error = "Chỉ quản trị viên được quản lý tổ chức." });
        var (ok, msg, org) = await svc.RotateOrgKeyAsync(id);
        return ok ? Ok(new { ok, msg, apiKey = org!.ApiKey, apiKeyMasked = MaskKey(org.ApiKey) }) : BadRequest(new { error = msg });
    }

    // ── Reconciliation BI Report ────────────────────────────────────────────
    [HttpGet("reports/recon-bi")]
    public async Task<IActionResult> ReconBi() => Ok(await svc.GetReconBiAsync());

    [HttpGet("reports/dso-leakage-bi")]
    public async Task<IActionResult> DsoLeakageBi() => Ok(await W23.GetDsoLeakageBiAsync());

    // ── Wave 2 & 3: Importer, Dry-Run, Smart-Match, Maker-Checker, Portal, Masters ──
    [HttpPost("imports/statements")]
    public async Task<IActionResult> ImportStatements([FromBody] StatementImportReq req)
    {
        try
        {
            var res = await W23.ImportStatementsAsync(req);
            await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
            return Ok(res);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("imports/batches")]
    public async Task<IActionResult> ImportBatches([FromQuery] string? sourceType = null, [FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetImportBatchesAsync(sourceType, q, page, pageSize));

    [HttpGet("imports/batches/{id:int}")]
    public async Task<IActionResult> ImportBatchDetail(int id)
    {
        var detail = await W23.GetImportBatchDetailAsync(id);
        return detail == null ? NotFound(new { error = "Không tìm thấy lô nạp sao kê." }) : Ok(detail);
    }

    [HttpPost("tolerance-rules/{id:int}/dry-run")]
    public async Task<IActionResult> DryRunRule(int id)
    {
        try { return Ok(await W23.DryRunRuleAsync(id)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpPost("three-way/smart-run")]
    public async Task<IActionResult> SmartRunThreeWay([FromBody] RunThreeWayReq? r = null)
    {
        var res = await W23.RunSmartThreeWayMatchAsync(r?.RuleId);
        await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return Ok(res);
    }

    [HttpPost("disputes/{id:int}/propose-writeoff")]
    public async Task<IActionResult> ProposeWriteOff(int id, [FromBody] WriteOffProposeReq r)
    {
        var (ok, msg, t) = await W23.ProposeWriteOffAsync(id, r.GlCode ?? "6425", r.Amount, r.Note, r.MakerId ?? "recon_maker");
        return ok ? Ok(new { ok, msg, ticket = ToDisputeDto(t!) }) : BadRequest(new { error = msg });
    }

    [HttpPost("disputes/{id:int}/approve-writeoff")]
    public async Task<IActionResult> ApproveWriteOff(int id, [FromBody] WriteOffApproveReq r)
    {
        var (ok, msg, t) = await W23.ApproveWriteOffAsync(id, r.CheckerId ?? "", r.Note);
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg, ticket = ToDisputeDto(t!) }) : BadRequest(new { error = msg });
    }

    [HttpPost("disputes/{id:int}/reject-writeoff")]
    public async Task<IActionResult> RejectWriteOff(int id, [FromBody] WriteOffApproveReq r)
    {
        var (ok, msg, t) = await W23.RejectWriteOffAsync(id, r.CheckerId ?? "", r.Note);
        return ok ? Ok(new { ok, msg, ticket = ToDisputeDto(t!) }) : BadRequest(new { error = msg });
    }

    [HttpPost("ledger/{id:int}/reverse")]
    public async Task<IActionResult> ReverseLedger(int id, [FromBody] ReverseLedgerReq? r = null)
    {
        var (ok, msg, rev) = await W23.ReverseLedgerEntryAsync(id, r?.Actor ?? "chief_acc", r?.Reason);
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg, id = rev!.Id, docNo = rev.DocNo }) : BadRequest(new { error = msg });
    }

    [HttpGet("credit-check")]
    public async Task<IActionResult> CreditCheck([FromQuery] string partnerCode, [FromQuery] decimal orderAmount = 0m)
    {
        var res = await W23.CheckPartnerCreditAsync(partnerCode, orderAmount);
        return res == null ? NotFound(new { error = "Không tìm thấy đối tác." }) : Ok(res);
    }

    [HttpPost("statements/{id:int}/issue-portal-token")]
    public async Task<IActionResult> IssuePortalToken(int id, [FromBody] PortalActorReq? r = null)
    {
        var (ok, msg, tok) = await W23.IssuePortalTokenAsync(id, r?.Actor ?? "recon_ops");
        return ok ? Ok(new { ok, msg, data = tok }) : BadRequest(new { error = msg });
    }

    [HttpGet("portal-tokens")]
    public async Task<IActionResult> ListPortalTokens([FromQuery] string? q = null)
        => Ok(new { items = await W23.ListPortalTokensAsync(q) });

    [AllowAnonymous]
    [HttpGet("portal/{token}")]
    public async Task<IActionResult> GetPortalStatement(string token)
    {
        var view = await W23.GetPortalStatementAsync(token);
        return view == null ? NotFound(new { error = "Liên kết Portal không tồn tại." }) : Ok(view);
    }

    [AllowAnonymous]
    [HttpGet("portal/{token}/detail")]
    public async Task<IActionResult> GetPortalWorkspaceDetail(string token)
    {
        var detail = await W23.GetPortalWorkspaceDetailAsync(token);
        return detail == null ? NotFound(new { error = "Liên kết Portal không tồn tại." }) : Ok(detail);
    }

    [AllowAnonymous]
    [HttpPost("portal/{token}/respond")]
    public async Task<IActionResult> RespondPortalStatement(string token, [FromBody] PortalRespondReq r)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (ok, msg, view) = await W23.RespondPortalStatementAsync(token, r.OtpCode ?? "", r.Confirm, r.DisputeNote, ip);
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg, data = view }) : BadRequest(new { error = msg });
    }

    [AllowAnonymous]
    [HttpGet("portal/{token}/confirmation-letter.pdf")]
    public async Task<IActionResult> ExportPortalConfirmationLetterPdf(string token, [FromServices] IReconExportService exportSvc)
    {
        var detail = await W23.GetPortalWorkspaceDetailAsync(token);
        if (detail == null) return NotFound(new { error = "Liên kết Portal không tồn tại." });
        if (detail.OrgId != Guid.Empty) tenant.OrgId = detail.OrgId;
        var bytes = await exportSvc.ExportConfirmationLetterPdfAsync(
            detail.PartnerId > 0 ? detail.PartnerId : null,
            detail.Portal.StatementId);
        var fname = $"Thu-Xac-Nhan-Cong-No-{detail.Portal.StatementNo}.pdf";
        return File(bytes, "application/pdf", fname);
    }

    [AllowAnonymous]
    [HttpGet("portal/{token}/statement.xlsx")]
    public async Task<IActionResult> ExportPortalStatementExcel(string token, [FromServices] IReconExportService exportSvc)
    {
        var detail = await W23.GetPortalWorkspaceDetailAsync(token);
        if (detail == null) return NotFound(new { error = "Liên kết Portal không tồn tại." });
        var req = new TableExportRequest(
            Title: $"Đối soát Công nợ {detail.Portal.StatementNo}",
            Subtitle: null,
            FileName: $"{detail.Portal.StatementNo}.xlsx",
            Headers: ["Ngày CT", "Số chứng từ", "Nghiệp vụ", "Phát sinh Nợ (VND)", "Phát sinh Có (VND)", "Số dư lũy kế (VND)", "Hạn TT", "Diễn giải"],
            Rows: detail.RunningLines.Select(l => new List<object?>
            {
                l.EntryDate.ToString("dd/MM/yyyy"),
                l.DocNo,
                l.TypeText,
                l.Debit,
                l.Credit,
                l.RunningBalance,
                l.DueDate?.ToString("dd/MM/yyyy") ?? "—",
                l.Note ?? ""
            }).ToList(),
            ColumnWidths: null);
        var bytes = exportSvc.ExportTableExcel(req);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{detail.Portal.StatementNo}.xlsx");
    }

    // Bank Accounts Master
    [HttpGet("bank-accounts")]
    public async Task<IActionResult> BankAccounts([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetBankAccountsAsync(q, page, pageSize));

    [HttpPost("bank-accounts")]
    public async Task<IActionResult> CreateBankAccount([FromBody] BankAccount input)
    {
        input.Id = 0;
        var (ok, msg, row) = await W23.SaveBankAccountAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpPut("bank-accounts/{id:int}")]
    public async Task<IActionResult> UpdateBankAccount(int id, [FromBody] BankAccount input)
    {
        input.Id = id;
        var (ok, msg, row) = await W23.SaveBankAccountAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpDelete("bank-accounts/{id:int}")]
    public async Task<IActionResult> DeleteBankAccount(int id)
    {
        var (ok, msg) = await W23.DeleteBankAccountAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    // Marketplace Channels Master
    [HttpGet("marketplace-channels")]
    public async Task<IActionResult> MarketplaceChannels([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetMarketplaceChannelsAsync(q, page, pageSize));

    [HttpPost("marketplace-channels")]
    public async Task<IActionResult> CreateMarketplaceChannel([FromBody] MarketplaceChannel input)
    {
        input.Id = 0;
        var (ok, msg, row) = await W23.SaveMarketplaceChannelAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpPut("marketplace-channels/{id:int}")]
    public async Task<IActionResult> UpdateMarketplaceChannel(int id, [FromBody] MarketplaceChannel input)
    {
        input.Id = id;
        var (ok, msg, row) = await W23.SaveMarketplaceChannelAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpDelete("marketplace-channels/{id:int}")]
    public async Task<IActionResult> DeleteMarketplaceChannel(int id)
    {
        var (ok, msg) = await W23.DeleteMarketplaceChannelAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    // Shipping Carriers Master
    [HttpGet("shipping-carriers")]
    public async Task<IActionResult> ShippingCarriers([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetShippingCarriersAsync(q, page, pageSize));

    [HttpPost("shipping-carriers")]
    public async Task<IActionResult> CreateShippingCarrier([FromBody] ShippingCarrier input)
    {
        input.Id = 0;
        var (ok, msg, row) = await W23.SaveShippingCarrierAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpPut("shipping-carriers/{id:int}")]
    public async Task<IActionResult> UpdateShippingCarrier(int id, [FromBody] ShippingCarrier input)
    {
        input.Id = id;
        var (ok, msg, row) = await W23.SaveShippingCarrierAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpDelete("shipping-carriers/{id:int}")]
    public async Task<IActionResult> DeleteShippingCarrier(int id)
    {
        var (ok, msg) = await W23.DeleteShippingCarrierAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    // Payment Terms & Variance Reasons
    [HttpGet("payment-terms")]
    public async Task<IActionResult> PaymentTerms([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetPaymentTermsAsync(q, page, pageSize));

    [HttpPost("payment-terms")]
    public async Task<IActionResult> CreatePaymentTerm([FromBody] PaymentTerm input)
    {
        input.Id = 0;
        var (ok, msg, row) = await W23.SavePaymentTermAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpPut("payment-terms/{id:int}")]
    public async Task<IActionResult> UpdatePaymentTerm(int id, [FromBody] PaymentTerm input)
    {
        input.Id = id;
        var (ok, msg, row) = await W23.SavePaymentTermAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpDelete("payment-terms/{id:int}")]
    public async Task<IActionResult> DeletePaymentTerm(int id)
    {
        var (ok, msg) = await W23.DeletePaymentTermAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    [HttpGet("variance-reasons")]
    public async Task<IActionResult> VarianceReasons([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetVarianceReasonsAsync(q, page, pageSize));

    [HttpPost("variance-reasons")]
    public async Task<IActionResult> CreateVarianceReason([FromBody] VarianceReasonCode input)
    {
        input.Id = 0;
        var (ok, msg, row) = await W23.SaveVarianceReasonAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpPut("variance-reasons/{id:int}")]
    public async Task<IActionResult> UpdateVarianceReason(int id, [FromBody] VarianceReasonCode input)
    {
        input.Id = id;
        var (ok, msg, row) = await W23.SaveVarianceReasonAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpDelete("variance-reasons/{id:int}")]
    public async Task<IActionResult> DeleteVarianceReason(int id)
    {
        var (ok, msg) = await W23.DeleteVarianceReasonAsync(id);
        return ok ? Ok(new { ok, msg }) : BadRequest(new { error = msg });
    }

    // Fiscal Periods, Netting & Audit Logs
    [HttpGet("fiscal-periods")]
    public async Task<IActionResult> FiscalPeriods([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetFiscalPeriodsAsync(q, page, pageSize));

    [HttpPost("fiscal-periods")]
    public async Task<IActionResult> CreateFiscalPeriod([FromBody] FiscalPeriod input)
    {
        var (ok, msg, row) = await W23.SaveFiscalPeriodAsync(input);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpPost("fiscal-periods/{id:int}/close")]
    public async Task<IActionResult> CloseFiscalPeriod(int id, [FromBody] PeriodCloseReq r)
    {
        var (ok, msg, row) = await W23.CloseFiscalPeriodAsync(id, r.ToStatus ?? "SoftClosed", r.Actor ?? "chief_acc", r.Reason);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpGet("netting-batches")]
    public async Task<IActionResult> NettingBatches([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetNettingBatchesAsync(q, page, pageSize));

    [HttpGet("netting-batches/{id:int}")]
    public async Task<IActionResult> NettingBatchDetail(int id)
    {
        var detail = await W23.GetNettingBatchDetailAsync(id);
        return detail == null ? NotFound(new { error = "Không tìm thấy lô bù trừ công nợ." }) : Ok(detail);
    }

    [HttpPost("netting-batches")]
    public async Task<IActionResult> CreateNettingBatch([FromBody] NettingReq r)
    {
        var (ok, msg, row) = await W23.CreateNettingBatchAsync(r.PartnerId, r.Amount, r.MakerId ?? "arap_acc", r.Notes);
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpPost("netting-batches/{id:int}/approve")]
    public async Task<IActionResult> ApproveNettingBatch(int id, [FromBody] WriteOffApproveReq r)
    {
        var (ok, msg, row) = await W23.ApproveNettingBatchAsync(id, r.CheckerId ?? "");
        if (ok) await cache.RemoveByPrefixAsync($"recon:dash:{tenant.OrgId}");
        return ok ? Ok(new { ok, msg, row }) : BadRequest(new { error = msg });
    }

    [HttpGet("audit-logs")]
    public async Task<IActionResult> AuditLogs([FromQuery] string? q = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 15)
        => Ok(await W23.GetAuditLogsAsync(q, page, pageSize));

    private static string MaskKey(string key) => string.IsNullOrEmpty(key) ? "" : key.Length <= 8 ? "****" : $"{key[..Math.Min(6, key.Length)]}****{key[^4..]}";

    private static object ToDisputeDto(DisputeTicket d) => new
    {
        d.Id, d.TicketNo, d.Title, d.PartnerId, d.PartnerCode,
        partnerName = d.PartnerName ?? d.Partner?.Name, d.SourceChannel, d.RefDocNo,
        d.StatementId, d.BankLineId, d.PlatformCodLineId, d.LedgerEntryId, d.MatchGroupCode,
        d.DiscrepancyAmount, d.ReasonCode,
        status = (int)d.Status, statusText = Ui.Dispute(d.Status).text, statusCss = Ui.Dispute(d.Status).css,
        d.SlaDueAt, isSlaBreached = d.Status is not DisputeStatus.Resolved and not DisputeStatus.WriteOff && d.SlaDueAt < DateTime.UtcNow,
        d.AssignedTo, d.WriteOffGlCode, d.ResolutionNote,
        d.ApprovalStatus, d.MakerId, d.CheckerId, d.ProposedWriteOffGl, d.ProposedAmount, d.AdjustmentEntryId,
        d.ActivityLogJson, d.ResolvedAt, d.CreatedAt, d.UpdatedAt
    };
}

public class WriteOffProposeReq { public string? GlCode { get; set; } public decimal Amount { get; set; } public string? Note { get; set; } public string? MakerId { get; set; } }
public class WriteOffApproveReq { public string? CheckerId { get; set; } public string? Note { get; set; } }
public class ReverseLedgerReq { public string? Actor { get; set; } public string? Reason { get; set; } }
public class PortalActorReq { public string? Actor { get; set; } }
public class PortalRespondReq { public string? OtpCode { get; set; } public bool Confirm { get; set; } public string? DisputeNote { get; set; } }
public class PeriodCloseReq { public string? ToStatus { get; set; } public string? Actor { get; set; } public string? Reason { get; set; } }
public class NettingReq { public int PartnerId { get; set; } public decimal Amount { get; set; } public string? MakerId { get; set; } public string? Notes { get; set; } }

public record AgingDto(decimal Current, decimal B1_30, decimal B31_60, decimal B61_90, decimal Over90)
{
    public static AgingDto From(Aging a) => new(a.Current, a.B1_30, a.B31_60, a.B61_90, a.Over90);
}
public record DashDto(decimal TotalReceivable, int PartnerCount, int OverdueCount, int PendingStatements, AgingDto Aging, List<TopDto> Top);
public record TopDto(int Id, string Partner, decimal Balance, decimal Overdue);

public record PartnerMediaReq(string? ImageUrl, string? VideoUrl, string? PdfUrl);

public class PartnerReq
{
    public string Name { get; set; } = ""; public string? Code { get; set; } public string? PartnerType { get; set; }
    public int Direction { get; set; } public string? TaxCode { get; set; } public string? Phone { get; set; }
    public string? Email { get; set; } public string? Address { get; set; } public int PaymentTermDays { get; set; } = 30;
    public decimal CreditLimit { get; set; } public decimal OpeningBalance { get; set; } public decimal OpeningApBalance { get; set; }
    public string? BankAccountNo { get; set; } public string? BankName { get; set; } public string? Status { get; set; }
}
public class EntryReq
{
    public DateTime EntryDate { get; set; } public string? DocNo { get; set; } public int Type { get; set; }
    public int Direction { get; set; } public decimal Amount { get; set; } public DateTime? DueDate { get; set; }
    public string? Note { get; set; } public string? ChannelCode { get; set; }
}
public class StatementReq { public int PartnerId { get; set; } public DateTime? From { get; set; } public DateTime? To { get; set; } }
public class StmtStatusReq { public int Status { get; set; } public string? Note { get; set; } }
public class RunThreeWayReq { public int? RuleId { get; set; } }
public class ManualMatchReq { public int? BankLineId { get; set; } public int? PlatformLineId { get; set; } public int? LedgerEntryId { get; set; } public string? Note { get; set; } }
public class UnmatchReq { public string? GroupCode { get; set; } }
public class BankLineReq
{
    public string? BankCode { get; set; } public string? AccountNumber { get; set; } public DateTime TransactionDate { get; set; }
    public DateTime ValueDate { get; set; } public string? BankRefNo { get; set; } public int? PartnerId { get; set; }
    public string? PartnerCode { get; set; } public string? CounterpartyName { get; set; } public string? Description { get; set; }
    public int TxDirection { get; set; } public decimal Amount { get; set; } public string? ParsedDocNo { get; set; }
}
public class PlatformLineReq
{
    public string? SourceType { get; set; } public string? PlatformCode { get; set; } public string? OrderCode { get; set; }
    public string? TrackingNo { get; set; } public int? PartnerId { get; set; } public DateTime OrderDate { get; set; }
    public DateTime SettlementDate { get; set; } public decimal GrossAmount { get; set; } public decimal PlatformFee { get; set; }
    public decimal TaxWithheld { get; set; } public decimal NetPayoutAmount { get; set; } public string? BankRefNo { get; set; }
    public string? DiscrepancyReason { get; set; }
}
public class ToleranceRuleReq
{
    public string? Code { get; set; } public string? Name { get; set; } public string? Scope { get; set; }
    public int Priority { get; set; } = 1; public decimal MaxAmountToleranceVnd { get; set; } = 5000;
    public decimal MaxPctTolerance { get; set; } = 0.5m; public int DateWindowDays { get; set; } = 3;
    public bool AutoWriteOffFeeDiff { get; set; } = true; public string? GlAccountCode { get; set; } public bool IsActive { get; set; } = true;
}
public class DisputeReq
{
    public string? TicketNo { get; set; } public string? Title { get; set; } public int? PartnerId { get; set; }
    public string? SourceChannel { get; set; } public string? RefDocNo { get; set; } public decimal DiscrepancyAmount { get; set; }
    public string? ReasonCode { get; set; } public string? AssignedTo { get; set; } public string? ResolutionNote { get; set; }
}
public class DisputeTransitionReq { public int Status { get; set; } public string? Note { get; set; } public string? WriteOffGlCode { get; set; } public string? Actor { get; set; } }
public class DisputeCommentReq { public string? Note { get; set; } public string? Actor { get; set; } }
public class OrgReq
{
    public string? Code { get; set; } public string? Name { get; set; } public string? TaxCode { get; set; }
    public string? Address { get; set; } public string? Phone { get; set; } public string? Email { get; set; }
    public string? AccountingStandard { get; set; } public string? DefaultCurrency { get; set; }
    public string? LegalRepName { get; set; } public bool IsActive { get; set; } = true;
}
