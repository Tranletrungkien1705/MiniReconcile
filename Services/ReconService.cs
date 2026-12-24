using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Models;

namespace MiniReconcile.Services;

public record PartnerBalance(Partner Partner, decimal Balance, decimal Overdue, Aging Aging);
public record AgingBucket(string Label, decimal Amount);
public record Aging(decimal Current, decimal B1_30, decimal B31_60, decimal B61_90, decimal Over90)
{
    public decimal Total => Current + B1_30 + B31_60 + B61_90 + Over90;
    public List<AgingBucket> Buckets() => new()
    {
        new("Trong hạn", Current), new("1–30 ngày", B1_30), new("31–60 ngày", B31_60),
        new("61–90 ngày", B61_90), new(">90 ngày", Over90)
    };
}
public record ReconDash(decimal TotalReceivable, int PartnerCount, int OverdueCount, int PendingStatements, Aging Aging, List<PartnerBalance> Top);
public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize, int TotalPages);

public record Tt48TierDto(string TierCode, string Label, int RatePct, decimal ExposureAmount, decimal ProvisionAmount);
public record AgingPartnerRowDto(
    int PartnerId, string Code, string Name, string PartnerType, string Direction, string Status,
    decimal TotalBalance, decimal Current, decimal B0_30, decimal B31_60, decimal B61_90, decimal Over90,
    decimal OverdueTotal, int MaxDaysOverdue, int Tt48RatePct, decimal Tt48Provision);
public record AgingOpenItemDto(
    string DocNo, DateTime EntryDate, DateTime? DueDate, decimal OriginalAmount, decimal RemainingAmount,
    int DaysOverdue, string Bucket, int Tt48RatePct, decimal Tt48Provision, string ChannelCode, string? Note);
public record AgingSummaryDto(
    decimal TotalBalance, decimal Current, decimal B0_30, decimal B31_60, decimal B61_90, decimal Over90,
    decimal OverdueTotal, decimal Tt48ProvisionTotal);
public record AgingReportDto(
    DateTime AsOf,
    AgingSummaryDto ArSummary,
    AgingSummaryDto ApSummary,
    List<Tt48TierDto> Tt48Tiers,
    List<AgingPartnerRowDto> ArRows,
    List<AgingPartnerRowDto> ApRows);
public record PartnerAgingDetailDto(
    int PartnerId, string Code, string Name, string PartnerType, string Direction,
    decimal ArBalance, decimal ApBalance, decimal Tt48ProvisionTotal,
    AgingSummaryDto ArSummary, AgingSummaryDto ApSummary,
    List<AgingOpenItemDto> ArOpenItems, List<AgingOpenItemDto> ApOpenItems);

public record ThreeWayRunResult(
    int MatchedExact,
    int MatchedWithTolerance,
    int DisputedCount,
    int TicketsCreated,
    decimal TotalMatchedValue,
    decimal TotalVariance,
    int RemainingUnmatchedBank,
    int RemainingUnmatchedPlatform,
    int RemainingUnmatchedLedger,
    List<string> MatchGroups);

public interface IReconService
{
    Task<List<Partner>> PartnersAsync(string? q);
    Task<List<PartnerBalance>> PartnerBalancesAsync();
    Task<Partner?> GetPartnerAsync(int id);
    Task<int> CreatePartnerAsync(Partner p);
    Task<(bool ok, string msg, int id)> CreatePartnerSafeAsync(Partner p);
    Task<(bool ok, string msg)> UpdatePartnerAsync(int id, Partner p);
    Task<(bool ok, string msg)> DeletePartnerAsync(int id);
    Task<(bool ok, string msg)> SetPartnerMediaAsync(int id, string? image, string? video, string? pdf);

    Task<decimal> BalanceOfAsync(int partnerId, DateTime? asOf = null);
    Task<List<LedgerEntry>> LedgerAsync(int partnerId);
    Task<(bool ok, string msg)> AddEntryAsync(LedgerEntry e);
    Task<(bool ok, string msg)> UpdateEntryAsync(int id, LedgerEntry e);
    Task<(bool ok, string msg)> DeleteEntryAsync(int id);

    Task<Aging> AgingForAsync(int partnerId, DateTime asOf);
    Task<Aging> AgingAllAsync(DateTime asOf);
    Task<AgingReportDto> GetAgingReportAsync(DateTime? asOf = null);
    Task<PartnerAgingDetailDto?> GetPartnerAgingDetailAsync(int partnerId, DateTime? asOf = null);

    Task<List<Statement>> StatementsAsync(StatementStatus? status);
    Task<Statement?> GetStatementAsync(int id);
    Task<List<LedgerEntry>> StatementLinesAsync(int statementId);
    Task<(bool ok, string msg, int id)> CreateStatementAsync(int partnerId, DateTime from, DateTime to);
    Task<(bool ok, string msg)> SetStatusAsync(int id, StatementStatus status, string? note);
    Task<(bool ok, string msg)> DeleteStatementAsync(int id);
    Task<ReconDash> DashboardAsync();

    // 3-Way Matching & Rules
    Task<List<BankStatementLine>> BankLinesAsync(ThreeWayMatchStatus? status = null, string? q = null);
    Task<(bool ok, string msg, int id)> CreateBankLineAsync(BankStatementLine line);
    Task<(bool ok, string msg)> UpdateBankLineAsync(int id, BankStatementLine line);
    Task<(bool ok, string msg)> DeleteBankLineAsync(int id);

    Task<List<PlatformCodLine>> PlatformLinesAsync(ThreeWayMatchStatus? status = null, string? platform = null, string? q = null);
    Task<(bool ok, string msg, int id)> CreatePlatformLineAsync(PlatformCodLine line);
    Task<(bool ok, string msg)> UpdatePlatformLineAsync(int id, PlatformCodLine line);
    Task<(bool ok, string msg)> DeletePlatformLineAsync(int id);

    Task<List<MatchingToleranceRule>> ToleranceRulesAsync();
    Task<(bool ok, string msg, int id)> CreateToleranceRuleAsync(MatchingToleranceRule rule);
    Task<(bool ok, string msg)> UpdateToleranceRuleAsync(int id, MatchingToleranceRule rule);
    Task<(bool ok, string msg)> DeleteToleranceRuleAsync(int id);

    Task<object> GetThreeWayWorkbenchAsync();
    Task<ThreeWayRunResult> RunThreeWayMatchAsync(int? ruleId = null);
    Task<(bool ok, string msg, string? groupCode)> ManualMatchAsync(int? bankLineId, int? platformLineId, int? ledgerEntryId, string? note);
    Task<(bool ok, string msg)> UnmatchGroupAsync(string groupCode);

    // Dispute Tickets
    Task<List<DisputeTicket>> DisputesAsync(DisputeStatus? status = null, string? q = null);
    Task<DisputeTicket?> GetDisputeAsync(int id);
    Task<(bool ok, string msg, DisputeTicket? ticket)> CreateDisputeAsync(DisputeTicket ticket);
    Task<(bool ok, string msg, DisputeTicket? ticket)> UpdateDisputeAsync(int id, DisputeTicket ticket);
    Task<(bool ok, string msg)> DeleteDisputeAsync(int id);
    Task<(bool ok, string msg, DisputeTicket? ticket)> TransitionDisputeAsync(int id, DisputeStatus toStatus, string? note, string? writeOffGlCode, string? actor);
    Task<(bool ok, string msg, DisputeTicket? ticket)> AddDisputeCommentAsync(int id, string note, string? actor);

    // Orgs & BI
    Task<List<Org>> OrgsAsync();
    Task<(bool ok, string msg, Org? org)> CreateOrgAsync(Org o);
    Task<(bool ok, string msg, Org? org)> UpdateOrgAsync(Guid id, Org o);
    Task<(bool ok, string msg)> DeleteOrgAsync(Guid id);
    Task<(bool ok, string msg, Org? org)> RotateOrgKeyAsync(Guid id);
    Task<object> GetReconBiAsync();
    Task<object> GetWorkflowSummaryAsync();
}

public class ReconService(AppDbContext db) : IReconService
{
    public static int NormalizePageSize(int? size) => size is 15 or 25 or 50 ? size.Value : 15;

    public static PagedResult<T> Paginate<T>(IReadOnlyList<T> all, int page, int pageSize)
    {
        var ps = NormalizePageSize(pageSize);
        var total = all.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)ps));
        var p = Math.Clamp(page, 1, totalPages);
        var items = all.Skip((p - 1) * ps).Take(ps).ToList();
        return new PagedResult<T>(items, total, p, ps, totalPages);
    }

    public Task<List<Partner>> PartnersAsync(string? q)
    {
        var query = db.Partners.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var pat = $"%{q.Trim()}%";
            query = query.Where(p => EF.Functions.Like(p.Name, pat) || EF.Functions.Like(p.Code, pat));
        }
        return query.AsNoTracking().OrderBy(p => p.Code).ToListAsync();
    }

    public async Task<List<PartnerBalance>> PartnerBalancesAsync()
    {
        var today = DateTime.Today;
        var partners = await db.Partners.AsNoTracking().OrderBy(p => p.Code).ToListAsync();
        var entries = await db.Ledger.AsNoTracking().ToListAsync();
        var result = new List<PartnerBalance>();
        foreach (var p in partners)
        {
            var es = entries.Where(e => e.PartnerId == p.Id && e.Direction != LedgerDirection.AP).ToList();
            var bal = p.OpeningBalance + es.Sum(e => e.Signed);
            var aging = ComputeAging(p, es, today);
            result.Add(new PartnerBalance(p, bal, aging.Total - aging.Current, aging));
        }
        return result;
    }

    public Task<Partner?> GetPartnerAsync(int id) => db.Partners.FirstOrDefaultAsync(p => p.Id == id);

    public async Task<int> CreatePartnerAsync(Partner p)
    {
        if (string.IsNullOrWhiteSpace(p.Code)) p.Code = $"KH{await db.Partners.CountAsync() + 1:D4}";
        p.Code = p.Code.Trim().ToUpperInvariant();
        db.Partners.Add(p); await db.SaveChangesAsync(); return p.Id;
    }

    public async Task<(bool ok, string msg, int id)> CreatePartnerSafeAsync(Partner p)
    {
        if (string.IsNullOrWhiteSpace(p.Name)) return (false, "Vui lòng nhập tên đối tác.", 0);
        var code = string.IsNullOrWhiteSpace(p.Code) ? $"KH{await db.Partners.CountAsync() + 1:D4}" : p.Code.Trim().ToUpperInvariant();
        if (await db.Partners.AnyAsync(x => x.Code == code))
            return (false, $"Mã đối tác '{code}' đã tồn tại.", 0);
        p.Code = code;
        p.Name = p.Name.Trim();
        p.CreatedAt = DateTime.UtcNow;
        p.UpdatedAt = DateTime.UtcNow;
        db.Partners.Add(p);
        await db.SaveChangesAsync();
        return (true, $"Đã thêm đối tác {p.Code}.", p.Id);
    }

    public async Task<(bool ok, string msg)> SetPartnerMediaAsync(int id, string? image, string? video, string? pdf)
    {
        var p = await db.Partners.FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return (false, "Không tìm thấy đối tác.");
        foreach (var (v, kind, name) in new[] { (image, "data:image/", "Ảnh"), (video, "data:video/", "Video"), (pdf, "data:application/pdf", "PDF") })
        {
            if (string.IsNullOrWhiteSpace(v)) continue;
            if (!v.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !v.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !v.StartsWith(kind, StringComparison.OrdinalIgnoreCase))
                return (false, $"{name}: chỉ nhận đường dẫn http(s) hoặc đúng loại tệp.");
            if (v.Length > 7_000_000) return (false, $"{name}: tệp tối đa 5 MB.");
        }
        (p.ImageUrl, p.VideoUrl, p.PdfUrl) = (image, video, pdf);
        await db.SaveChangesAsync();
        return (true, "Đã lưu tệp đối tác.");
    }

    public async Task<(bool ok, string msg)> UpdatePartnerAsync(int id, Partner p)
    {
        var ex = await db.Partners.FirstOrDefaultAsync(x => x.Id == id);
        if (ex == null) return (false, "Không tìm thấy đối tác.");
        if (string.IsNullOrWhiteSpace(p.Name)) return (false, "Vui lòng nhập tên đối tác.");
        var code = string.IsNullOrWhiteSpace(p.Code) ? ex.Code : p.Code.Trim().ToUpperInvariant();
        if (code != ex.Code && await db.Partners.AnyAsync(x => x.Code == code && x.Id != id))
            return (false, $"Mã đối tác '{code}' đã tồn tại.");

        ex.Code = code;
        ex.Name = p.Name.Trim();
        ex.PartnerType = string.IsNullOrWhiteSpace(p.PartnerType) ? ex.PartnerType : p.PartnerType.Trim();
        ex.Direction = p.Direction;
        ex.TaxCode = p.TaxCode?.Trim();
        ex.Phone = p.Phone?.Trim();
        ex.Email = p.Email?.Trim();
        ex.Address = p.Address?.Trim();
        ex.PaymentTermDays = p.PaymentTermDays > 0 ? p.PaymentTermDays : 30;
        ex.CreditLimit = p.CreditLimit;
        ex.OpeningBalance = p.OpeningBalance;
        ex.OpeningApBalance = p.OpeningApBalance;
        ex.BankAccountNo = p.BankAccountNo?.Trim();
        ex.BankName = p.BankName?.Trim();
        ex.Status = string.IsNullOrWhiteSpace(p.Status) ? ex.Status : p.Status;
        ex.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật hồ sơ đối tác.");
    }

    public async Task<(bool ok, string msg)> DeletePartnerAsync(int id)
    {
        var ex = await db.Partners.FirstOrDefaultAsync(x => x.Id == id);
        if (ex == null) return (false, "Không tìm thấy đối tác.");
        if (await db.Statements.AnyAsync(s => s.PartnerId == id))
            return (false, "Không thể xóa đối tác đã có bảng đối soát; hãy chuyển trạng thái sang Ngừng hoạt động.");
        if (await db.Ledger.AnyAsync(l => l.PartnerId == id))
            return (false, "Không thể xóa đối tác đã phát sinh sổ cái công nợ.");
        db.Partners.Remove(ex);
        await db.SaveChangesAsync();
        return (true, $"Đã xóa đối tác {ex.Code}.");
    }

    public async Task<decimal> BalanceOfAsync(int partnerId, DateTime? asOf = null)
    {
        var p = await db.Partners.FirstOrDefaultAsync(x => x.Id == partnerId);
        if (p == null) return 0;
        var q = db.Ledger.AsNoTracking().Where(e => e.PartnerId == partnerId && e.Direction != LedgerDirection.AP);
        if (asOf.HasValue) q = q.Where(e => e.EntryDate <= asOf.Value);
        var es = await q.ToListAsync();
        return p.OpeningBalance + es.Sum(e => e.Signed);
    }

    public Task<List<LedgerEntry>> LedgerAsync(int partnerId) =>
        db.Ledger.AsNoTracking().Where(e => e.PartnerId == partnerId).OrderBy(e => e.EntryDate).ThenBy(e => e.Id).ToListAsync();

    public async Task<(bool ok, string msg)> AddEntryAsync(LedgerEntry e)
    {
        if (e.Amount <= 0) return (false, "Số tiền phải > 0.");
        if (!await db.Partners.AnyAsync(p => p.Id == e.PartnerId)) return (false, "Không tìm thấy đối tác.");
        if (string.IsNullOrWhiteSpace(e.ChannelCode)) e.ChannelCode = "ERP";
        db.Ledger.Add(e); await db.SaveChangesAsync();
        return (true, e.Type == LedgerType.Debit ? "Đã ghi công nợ (ghi nợ)." : "Đã ghi nhận thanh toán.");
    }

    public async Task<(bool ok, string msg)> UpdateEntryAsync(int id, LedgerEntry e)
    {
        var ex = await db.Ledger.FirstOrDefaultAsync(x => x.Id == id);
        if (ex == null) return (false, "Không tìm thấy bút toán.");
        if (ex.StatementId.HasValue) return (false, "Bút toán đã đóng băng trong bảng đối soát, không thể sửa.");
        if (e.Amount <= 0) return (false, "Số tiền phải > 0.");
        ex.EntryDate = e.EntryDate == default ? ex.EntryDate : e.EntryDate;
        ex.DocNo = e.DocNo?.Trim() ?? ex.DocNo;
        ex.Type = e.Type;
        ex.Direction = e.Direction;
        ex.Amount = e.Amount;
        ex.DueDate = e.DueDate;
        ex.Note = e.Note;
        if (!string.IsNullOrWhiteSpace(e.ChannelCode)) ex.ChannelCode = e.ChannelCode.Trim();
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật bút toán.");
    }

    public async Task<(bool ok, string msg)> DeleteEntryAsync(int id)
    {
        var ex = await db.Ledger.FirstOrDefaultAsync(x => x.Id == id);
        if (ex == null) return (false, "Không tìm thấy bút toán.");
        if (ex.StatementId.HasValue) return (false, "Bút toán đã đóng băng trong bảng đối soát, không thể xóa.");
        db.Ledger.Remove(ex);
        await db.SaveChangesAsync();
        return (true, "Đã xóa bút toán.");
    }

    public async Task<Aging> AgingForAsync(int partnerId, DateTime asOf)
    {
        var p = await db.Partners.FirstOrDefaultAsync(x => x.Id == partnerId);
        if (p == null) return new Aging(0, 0, 0, 0, 0);
        var es = await db.Ledger.AsNoTracking().Where(e => e.PartnerId == partnerId && e.Direction != LedgerDirection.AP).ToListAsync();
        return ComputeAging(p, es, asOf);
    }

    public async Task<Aging> AgingAllAsync(DateTime asOf)
    {
        var partners = await db.Partners.AsNoTracking().ToListAsync();
        var entries = await db.Ledger.AsNoTracking().ToListAsync();
        decimal c = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0;
        foreach (var p in partners)
        {
            var a = ComputeAging(p, entries.Where(e => e.PartnerId == p.Id && e.Direction != LedgerDirection.AP).ToList(), asOf);
            c += a.Current; b1 += a.B1_30; b2 += a.B31_60; b3 += a.B61_90; b4 += a.Over90;
        }
        return new Aging(c, b1, b2, b3, b4);
    }

    // FIFO: phân bổ các khoản thanh toán (credit) vào các khoản ghi nợ cũ nhất trước,
    // phần ghi nợ chưa được cấn trừ được xếp tuổi nợ theo hạn thanh toán (hoặc ngày chứng từ).
    private static Aging ComputeAging(Partner p, List<LedgerEntry> entries, DateTime asOf)
    {
        var debits = new List<(DateTime age, decimal remain)>();
        if (p.OpeningBalance > 0) debits.Add((DateTime.MinValue, p.OpeningBalance));

        foreach (var e in entries.Where(e => e.Type == LedgerType.Debit).OrderBy(e => e.EntryDate).ThenBy(e => e.Id))
            debits.Add((e.DueDate ?? e.EntryDate, e.Amount));

        var credits = entries.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount)
                      + (p.OpeningBalance < 0 ? -p.OpeningBalance : 0);

        for (int i = 0; i < debits.Count && credits > 0; i++)
        {
            var pay = Math.Min(credits, debits[i].remain);
            debits[i] = (debits[i].age, debits[i].remain - pay);
            credits -= pay;
        }

        decimal c = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0;
        foreach (var (age, remain) in debits)
        {
            if (remain <= 0) continue;
            var days = age == DateTime.MinValue ? int.MaxValue : (asOf.Date - age.Date).Days;
            if (days <= 0) c += remain;
            else if (days <= 30) b1 += remain;
            else if (days <= 60) b2 += remain;
            else if (days <= 90) b3 += remain;
            else b4 += remain;
        }
        return new Aging(c, b1, b2, b3, b4);
    }

    public static int Tt48RateForDays(int overdueDays)
    {
        if (overdueDays <= 180) return 0;
        if (overdueDays <= 365) return 30;
        if (overdueDays <= 730) return 50;
        if (overdueDays <= 1095) return 70;
        return 100;
    }

    private static (AgingSummaryDto summary, List<AgingOpenItemDto> openItems, int maxOverdueDays, int topRate) ComputeDirectionalAging(
        decimal openingBalance, DateTime? openingDueDate, List<LedgerEntry> entries, DateTime asOf, bool computeTt48)
    {
        var debits = new List<(string docNo, DateTime entryDate, DateTime age, decimal orig, decimal remain, string ch, string? note, bool isOpening)>();
        if (openingBalance > 0)
            debits.Add(("DU-DAU-KY", asOf.AddYears(-1), openingDueDate ?? DateTime.MinValue, openingBalance, openingBalance, "OPENING", "Số dư đầu kỳ mang sang", true));

        foreach (var e in entries.Where(e => e.Type == LedgerType.Debit).OrderBy(e => e.EntryDate).ThenBy(e => e.Id))
            debits.Add((string.IsNullOrWhiteSpace(e.DocNo) ? $"CT-{e.Id}" : e.DocNo, e.EntryDate, e.DueDate ?? e.EntryDate, e.Amount, e.Amount, e.ChannelCode, e.Note, false));

        var credits = entries.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount)
                      + (openingBalance < 0 ? -openingBalance : 0);

        for (int i = 0; i < debits.Count && credits > 0; i++)
        {
            var pay = Math.Min(credits, debits[i].remain);
            var d = debits[i];
            debits[i] = (d.docNo, d.entryDate, d.age, d.orig, d.remain - pay, d.ch, d.note, d.isOpening);
            credits -= pay;
        }

        decimal c = 0, b0 = 0, b31 = 0, b61 = 0, b90 = 0, provTotal = 0;
        int maxDays = 0, maxRate = 0;
        var items = new List<AgingOpenItemDto>();

        foreach (var d in debits)
        {
            if (d.remain <= 0) continue;
            int rawDays = d.age == DateTime.MinValue ? 200 : (asOf.Date - d.age.Date).Days;
            int overdueDays = Math.Max(0, rawDays);
            if (overdueDays > maxDays) maxDays = overdueDays;

            string bucket;
            if (rawDays <= 0) { c += d.remain; bucket = "Trong hạn"; }
            else if (rawDays <= 30) { b0 += d.remain; bucket = "0-30 ngày"; }
            else if (rawDays <= 60) { b31 += d.remain; bucket = "31-60 ngày"; }
            else if (rawDays <= 90) { b61 += d.remain; bucket = "61-90 ngày"; }
            else { b90 += d.remain; bucket = ">90 ngày"; }

            int rate = computeTt48 ? Tt48RateForDays(overdueDays) : 0;
            if (rate > maxRate) maxRate = rate;
            decimal prov = computeTt48 ? Math.Round(d.remain * rate / 100m, 0) : 0m;
            provTotal += prov;

            items.Add(new AgingOpenItemDto(
                d.docNo, d.entryDate, d.age == DateTime.MinValue ? null : d.age,
                d.orig, d.remain, overdueDays, bucket, rate, prov, d.ch, d.note));
        }

        var overdueSum = b0 + b31 + b61 + b90;
        var summary = new AgingSummaryDto(c + overdueSum, c, b0, b31, b61, b90, overdueSum, provTotal);
        return (summary, items, maxDays, maxRate);
    }

    public async Task<AgingReportDto> GetAgingReportAsync(DateTime? asOf = null)
    {
        var date = (asOf ?? DateTime.Today).Date;
        var partners = await db.Partners.AsNoTracking().OrderBy(p => p.Code).ToListAsync();
        var entries = await db.Ledger.AsNoTracking().ToListAsync();

        var arRows = new List<AgingPartnerRowDto>();
        var apRows = new List<AgingPartnerRowDto>();
        var arOpenAll = new List<AgingOpenItemDto>();

        foreach (var p in partners)
        {
            var pe = entries.Where(e => e.PartnerId == p.Id).ToList();
            var arEntries = pe.Where(e => e.Direction != LedgerDirection.AP).ToList();
            if (p.Direction != LedgerDirection.AP || p.OpeningBalance != 0 || arEntries.Count > 0)
            {
                var (sum, items, maxD, topR) = ComputeDirectionalAging(p.OpeningBalance, null, arEntries, date, true);
                arOpenAll.AddRange(items);
                if (sum.TotalBalance != 0 || p.Direction != LedgerDirection.AP)
                {
                    arRows.Add(new AgingPartnerRowDto(
                        p.Id, p.Code, p.Name, p.PartnerType, "AR", p.Status,
                        sum.TotalBalance, sum.Current, sum.B0_30, sum.B31_60, sum.B61_90, sum.Over90,
                        sum.OverdueTotal, maxD, topR, sum.Tt48ProvisionTotal));
                }
            }

            var apEntries = pe.Where(e => e.Direction == LedgerDirection.AP).ToList();
            if (p.Direction == LedgerDirection.AP || p.Direction == LedgerDirection.Both || p.OpeningApBalance != 0 || apEntries.Count > 0)
            {
                var (sum, _, maxD, _) = ComputeDirectionalAging(p.OpeningApBalance, p.OpeningApDueDate, apEntries, date, false);
                if (sum.TotalBalance != 0 || p.OpeningApBalance > 0 || apEntries.Count > 0)
                {
                    apRows.Add(new AgingPartnerRowDto(
                        p.Id, p.Code, p.Name, p.PartnerType, "AP", p.Status,
                        sum.TotalBalance, sum.Current, sum.B0_30, sum.B31_60, sum.B61_90, sum.Over90,
                        sum.OverdueTotal, maxD, 0, 0m));
                }
            }
        }

        AgingSummaryDto SumRows(List<AgingPartnerRowDto> rows) => new(
            rows.Sum(x => x.TotalBalance), rows.Sum(x => x.Current), rows.Sum(x => x.B0_30),
            rows.Sum(x => x.B31_60), rows.Sum(x => x.B61_90), rows.Sum(x => x.Over90),
            rows.Sum(x => x.OverdueTotal), rows.Sum(x => x.Tt48Provision));

        var tiers = new List<Tt48TierDto>
        {
            BuildTier("<=180N", "Trong hạn & <= 6 tháng (0%)", 0, arOpenAll.Where(i => i.Tt48RatePct == 0)),
            BuildTier("181-365N", "Quá hạn >6 tháng – <1 năm (30%)", 30, arOpenAll.Where(i => i.Tt48RatePct == 30)),
            BuildTier("1-2Y", "Quá hạn 1 – <2 năm (50%)", 50, arOpenAll.Where(i => i.Tt48RatePct == 50)),
            BuildTier("2-3Y", "Quá hạn 2 – <3 năm (70%)", 70, arOpenAll.Where(i => i.Tt48RatePct == 70)),
            BuildTier(">=3Y", "Quá hạn >= 3 năm (100%)", 100, arOpenAll.Where(i => i.Tt48RatePct == 100))
        };

        return new AgingReportDto(
            date,
            SumRows(arRows),
            SumRows(apRows),
            tiers,
            arRows.OrderByDescending(x => x.TotalBalance).ToList(),
            apRows.OrderByDescending(x => x.TotalBalance).ToList());
    }

    private static Tt48TierDto BuildTier(string code, string label, int rate, IEnumerable<AgingOpenItemDto> items)
    {
        var list = items.ToList();
        return new Tt48TierDto(code, label, rate, list.Sum(x => x.RemainingAmount), list.Sum(x => x.Tt48Provision));
    }

    public async Task<PartnerAgingDetailDto?> GetPartnerAgingDetailAsync(int partnerId, DateTime? asOf = null)
    {
        var p = await db.Partners.FirstOrDefaultAsync(x => x.Id == partnerId);
        if (p == null) return null;
        var date = (asOf ?? DateTime.Today).Date;
        var pe = await db.Ledger.AsNoTracking().Where(e => e.PartnerId == partnerId).ToListAsync();
        var (arSum, arItems, _, _) = ComputeDirectionalAging(p.OpeningBalance, null, pe.Where(e => e.Direction != LedgerDirection.AP).ToList(), date, true);
        var (apSum, apItems, _, _) = ComputeDirectionalAging(p.OpeningApBalance, p.OpeningApDueDate, pe.Where(e => e.Direction == LedgerDirection.AP).ToList(), date, false);
        return new PartnerAgingDetailDto(
            p.Id, p.Code, p.Name, p.PartnerType, p.Direction.ToString(),
            arSum.TotalBalance, apSum.TotalBalance, arSum.Tt48ProvisionTotal,
            arSum, apSum, arItems, apItems);
    }

    public Task<List<Statement>> StatementsAsync(StatementStatus? status)
    {
        var q = db.Statements.AsNoTracking().Include(s => s.Partner).AsQueryable();
        if (status.HasValue) q = q.Where(s => s.Status == status.Value);
        return q.OrderByDescending(s => s.Id).ToListAsync();
    }

    public Task<Statement?> GetStatementAsync(int id) =>
        db.Statements.Include(s => s.Partner).FirstOrDefaultAsync(s => s.Id == id);

    public Task<List<LedgerEntry>> StatementLinesAsync(int statementId) =>
        db.Ledger.AsNoTracking().Where(e => e.StatementId == statementId).OrderBy(e => e.EntryDate).ThenBy(e => e.Id).ToListAsync();

    public async Task<(bool ok, string msg, int id)> CreateStatementAsync(int partnerId, DateTime from, DateTime to)
    {
        var p = await db.Partners.FirstOrDefaultAsync(x => x.Id == partnerId);
        if (p == null) return (false, "Không tìm thấy đối tác.", 0);
        if (to < from) return (false, "Khoảng thời gian không hợp lệ.", 0);

        var inPeriod = await db.Ledger.Where(e => e.PartnerId == partnerId && e.StatementId == null
                            && e.EntryDate >= from && e.EntryDate <= to)
                            .OrderBy(e => e.EntryDate).ThenBy(e => e.Id).ToListAsync();
        if (inPeriod.Count == 0) return (false, "Không có phát sinh chưa đối soát trong kỳ.", 0);

        var before = await db.Ledger.AsNoTracking().Where(e => e.PartnerId == partnerId && e.EntryDate < from).ToListAsync();
        var opening = p.OpeningBalance + before.Sum(e => e.Signed);

        var debit = inPeriod.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount);
        var credit = inPeriod.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount);

        using var tx = await db.Database.BeginTransactionAsync();
        var st = new Statement
        {
            No = $"DS{DateTime.Today:yyyyMM}-{p.Code}-{await db.Statements.CountAsync() + 1:D3}",
            PartnerId = partnerId, FromDate = from, ToDate = to,
            OpeningBalance = opening, TotalDebit = debit, TotalCredit = credit,
            ClosingBalance = opening + debit - credit, Status = StatementStatus.Draft
        };
        db.Statements.Add(st);
        await db.SaveChangesAsync();

        foreach (var e in inPeriod) e.StatementId = st.Id;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (true, $"Đã lập bảng đối soát {st.No} ({inPeriod.Count} dòng).", st.Id);
    }

    private static readonly Dictionary<StatementStatus, StatementStatus[]> _allowed = new()
    {
        [StatementStatus.Draft] = new[] { StatementStatus.Sent },
        [StatementStatus.Sent] = new[] { StatementStatus.Confirmed, StatementStatus.Disputed },
        [StatementStatus.Disputed] = new[] { StatementStatus.Sent, StatementStatus.Closed },
        [StatementStatus.Confirmed] = new[] { StatementStatus.Closed },
    };

    public async Task<(bool ok, string msg)> SetStatusAsync(int id, StatementStatus status, string? note)
    {
        var st = await db.Statements.FirstOrDefaultAsync(s => s.Id == id);
        if (st == null) return (false, "Không tìm thấy.");
        if (!_allowed.TryGetValue(st.Status, out var next) || !next.Contains(status))
            return (false, $"Không thể chuyển {st.Status} → {status}.");
        st.Status = status;
        if (status == StatementStatus.Confirmed) st.ConfirmedAt = DateTime.UtcNow;
        if (status == StatementStatus.Disputed) st.DisputeNote = note;
        await db.SaveChangesAsync();
        return (true, $"Đã cập nhật trạng thái: {status}.");
    }

    public async Task<(bool ok, string msg)> DeleteStatementAsync(int id)
    {
        var st = await db.Statements.FirstOrDefaultAsync(s => s.Id == id);
        if (st == null) return (false, "Không tìm thấy bảng đối soát.");
        if (st.Status != StatementStatus.Draft)
            return (false, "Chỉ được xóa bảng đối soát ở trạng thái Nháp (Draft).");
        var lines = await db.Ledger.Where(e => e.StatementId == id).ToListAsync();
        foreach (var l in lines) l.StatementId = null;
        db.Statements.Remove(st);
        await db.SaveChangesAsync();
        return (true, $"Đã xóa bảng đối soát {st.No} và mở khóa {lines.Count} bút toán.");
    }

    public async Task<ReconDash> DashboardAsync()
    {
        var balances = await PartnerBalancesAsync();
        var aging = await AgingAllAsync(DateTime.Today);
        var pending = await db.Statements.AsNoTracking().CountAsync(s => s.Status == StatementStatus.Sent || s.Status == StatementStatus.Disputed);
        return new ReconDash(
            balances.Sum(b => b.Balance),
            balances.Count,
            balances.Count(b => b.Overdue > 0),
            pending,
            aging,
            balances.Where(b => b.Balance != 0).OrderByDescending(b => b.Balance).Take(6).ToList());
    }

    // ── 3-Way Matching & Rules CRUD ─────────────────────────────────────────
    public async Task<List<BankStatementLine>> BankLinesAsync(ThreeWayMatchStatus? status = null, string? q = null)
    {
        var query = db.BankStatementLines.AsNoTracking().Include(b => b.Partner).AsQueryable();
        if (status.HasValue) query = query.Where(b => b.MatchStatus == status.Value);
        var list = await query.OrderByDescending(b => b.TransactionDate).ThenByDescending(b => b.Id).ToListAsync();
        if (string.IsNullOrWhiteSpace(q)) return list;
        var k = q.Trim();
        return list.Where(b =>
            b.BankRefNo.Contains(k, StringComparison.OrdinalIgnoreCase) ||
            b.Description.Contains(k, StringComparison.OrdinalIgnoreCase) ||
            (b.PartnerCode?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (b.ParsedDocNo?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
    }

    public async Task<(bool ok, string msg, int id)> CreateBankLineAsync(BankStatementLine line)
    {
        if (line.Amount <= 0) return (false, "Số tiền giao dịch ngân hàng phải > 0.", 0);
        if (string.IsNullOrWhiteSpace(line.BankRefNo)) line.BankRefNo = $"BNK-{DateTime.UtcNow:yyMMddHHmmss}";
        if (line.PartnerId.HasValue && string.IsNullOrWhiteSpace(line.PartnerCode))
            line.PartnerCode = (await db.Partners.FirstOrDefaultAsync(p => p.Id == line.PartnerId.Value))?.Code;
        line.CreatedAt = DateTime.UtcNow;
        db.BankStatementLines.Add(line);
        await db.SaveChangesAsync();
        return (true, $"Đã thêm dòng sao kê {line.BankRefNo}.", line.Id);
    }

    public async Task<(bool ok, string msg)> UpdateBankLineAsync(int id, BankStatementLine line)
    {
        var ex = await db.BankStatementLines.FirstOrDefaultAsync(b => b.Id == id);
        if (ex == null) return (false, "Không tìm thấy dòng sao kê.");
        if (line.Amount <= 0) return (false, "Số tiền phải > 0.");
        ex.BankCode = string.IsNullOrWhiteSpace(line.BankCode) ? ex.BankCode : line.BankCode;
        ex.AccountNumber = line.AccountNumber;
        ex.TransactionDate = line.TransactionDate == default ? ex.TransactionDate : line.TransactionDate;
        ex.ValueDate = line.ValueDate == default ? ex.TransactionDate : line.ValueDate;
        ex.BankRefNo = string.IsNullOrWhiteSpace(line.BankRefNo) ? ex.BankRefNo : line.BankRefNo.Trim();
        ex.PartnerId = line.PartnerId;
        ex.PartnerCode = line.PartnerCode;
        ex.CounterpartyName = line.CounterpartyName;
        ex.Description = line.Description;
        ex.TxDirection = line.TxDirection;
        ex.Amount = line.Amount;
        ex.ParsedDocNo = line.ParsedDocNo;
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật dòng sao kê ngân hàng.");
    }

    public async Task<(bool ok, string msg)> DeleteBankLineAsync(int id)
    {
        var ex = await db.BankStatementLines.FirstOrDefaultAsync(b => b.Id == id);
        if (ex == null) return (false, "Không tìm thấy dòng sao kê.");
        db.BankStatementLines.Remove(ex);
        await db.SaveChangesAsync();
        return (true, "Đã xóa dòng sao kê ngân hàng.");
    }

    public async Task<List<PlatformCodLine>> PlatformLinesAsync(ThreeWayMatchStatus? status = null, string? platform = null, string? q = null)
    {
        var query = db.PlatformCodLines.AsNoTracking().Include(p => p.Partner).AsQueryable();
        if (status.HasValue) query = query.Where(p => p.MatchStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(platform)) query = query.Where(p => p.PlatformCode == platform);
        var list = await query.OrderByDescending(p => p.SettlementDate).ThenByDescending(p => p.Id).ToListAsync();
        if (string.IsNullOrWhiteSpace(q)) return list;
        var k = q.Trim();
        return list.Where(p =>
            p.OrderCode.Contains(k, StringComparison.OrdinalIgnoreCase) ||
            (p.TrackingNo?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (p.BankRefNo?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false) ||
            p.PlatformCode.Contains(k, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public async Task<(bool ok, string msg, int id)> CreatePlatformLineAsync(PlatformCodLine line)
    {
        if (string.IsNullOrWhiteSpace(line.OrderCode)) return (false, "Cần mã đơn / phiên quyết toán (OrderCode).", 0);
        if (line.NetPayoutAmount <= 0 && line.GrossAmount <= 0) return (false, "Giá trị quyết toán phải > 0.", 0);
        if (line.NetPayoutAmount <= 0) line.NetPayoutAmount = Math.Max(0, line.GrossAmount - line.PlatformFee - line.TaxWithheld);
        line.CreatedAt = DateTime.UtcNow;
        db.PlatformCodLines.Add(line);
        await db.SaveChangesAsync();
        return (true, $"Đã thêm chứng từ Sàn/COD {line.OrderCode}.", line.Id);
    }

    public async Task<(bool ok, string msg)> UpdatePlatformLineAsync(int id, PlatformCodLine line)
    {
        var ex = await db.PlatformCodLines.FirstOrDefaultAsync(p => p.Id == id);
        if (ex == null) return (false, "Không tìm thấy chứng từ Sàn/COD.");
        ex.SourceType = string.IsNullOrWhiteSpace(line.SourceType) ? ex.SourceType : line.SourceType;
        ex.PlatformCode = string.IsNullOrWhiteSpace(line.PlatformCode) ? ex.PlatformCode : line.PlatformCode;
        ex.OrderCode = string.IsNullOrWhiteSpace(line.OrderCode) ? ex.OrderCode : line.OrderCode.Trim();
        ex.TrackingNo = line.TrackingNo;
        ex.PartnerId = line.PartnerId;
        ex.OrderDate = line.OrderDate == default ? ex.OrderDate : line.OrderDate;
        ex.SettlementDate = line.SettlementDate == default ? ex.SettlementDate : line.SettlementDate;
        ex.GrossAmount = line.GrossAmount;
        ex.PlatformFee = line.PlatformFee;
        ex.TaxWithheld = line.TaxWithheld;
        ex.NetPayoutAmount = line.NetPayoutAmount > 0 ? line.NetPayoutAmount : Math.Max(0, line.GrossAmount - line.PlatformFee - line.TaxWithheld);
        ex.BankRefNo = line.BankRefNo;
        ex.DiscrepancyReason = line.DiscrepancyReason;
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật chứng từ Sàn/COD.");
    }

    public async Task<(bool ok, string msg)> DeletePlatformLineAsync(int id)
    {
        var ex = await db.PlatformCodLines.FirstOrDefaultAsync(p => p.Id == id);
        if (ex == null) return (false, "Không tìm thấy chứng từ Sàn/COD.");
        db.PlatformCodLines.Remove(ex);
        await db.SaveChangesAsync();
        return (true, "Đã xóa chứng từ Sàn/COD.");
    }

    public Task<List<MatchingToleranceRule>> ToleranceRulesAsync() =>
        db.MatchingToleranceRules.AsNoTracking().OrderBy(r => r.Priority).ThenBy(r => r.Id).ToListAsync();

    public async Task<(bool ok, string msg, int id)> CreateToleranceRuleAsync(MatchingToleranceRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Name)) return (false, "Cần tên quy tắc dung sai.", 0);
        var code = string.IsNullOrWhiteSpace(rule.Code) ? $"TOL-{DateTime.UtcNow:HHmmss}" : rule.Code.Trim().ToUpperInvariant();
        if (await db.MatchingToleranceRules.AnyAsync(r => r.Code == code)) return (false, $"Mã rule '{code}' đã tồn tại.", 0);
        rule.Code = code;
        rule.Name = rule.Name.Trim();
        rule.CreatedAt = DateTime.UtcNow;
        db.MatchingToleranceRules.Add(rule);
        await db.SaveChangesAsync();
        return (true, $"Đã tạo quy tắc {rule.Code}.", rule.Id);
    }

    public async Task<(bool ok, string msg)> UpdateToleranceRuleAsync(int id, MatchingToleranceRule rule)
    {
        var ex = await db.MatchingToleranceRules.FirstOrDefaultAsync(r => r.Id == id);
        if (ex == null) return (false, "Không tìm thấy quy tắc dung sai.");
        if (string.IsNullOrWhiteSpace(rule.Name)) return (false, "Cần tên quy tắc dung sai.");
        ex.Name = rule.Name.Trim();
        ex.Scope = string.IsNullOrWhiteSpace(rule.Scope) ? ex.Scope : rule.Scope;
        ex.Priority = rule.Priority;
        ex.MaxAmountToleranceVnd = Math.Max(0, rule.MaxAmountToleranceVnd);
        ex.MaxPctTolerance = Math.Max(0, rule.MaxPctTolerance);
        ex.DateWindowDays = Math.Max(0, rule.DateWindowDays);
        ex.AutoWriteOffFeeDiff = rule.AutoWriteOffFeeDiff;
        ex.GlAccountCode = string.IsNullOrWhiteSpace(rule.GlAccountCode) ? ex.GlAccountCode : rule.GlAccountCode.Trim();
        ex.IsActive = rule.IsActive;
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật quy tắc dung sai.");
    }

    public async Task<(bool ok, string msg)> DeleteToleranceRuleAsync(int id)
    {
        var ex = await db.MatchingToleranceRules.FirstOrDefaultAsync(r => r.Id == id);
        if (ex == null) return (false, "Không tìm thấy quy tắc dung sai.");
        db.MatchingToleranceRules.Remove(ex);
        await db.SaveChangesAsync();
        return (true, "Đã xóa quy tắc dung sai.");
    }

    public async Task<object> GetThreeWayWorkbenchAsync()
    {
        var bank = await db.BankStatementLines.AsNoTracking().Include(b => b.Partner).OrderByDescending(b => b.TransactionDate).ThenByDescending(b => b.Id).ToListAsync();
        var plat = await db.PlatformCodLines.AsNoTracking().Include(p => p.Partner).OrderByDescending(p => p.SettlementDate).ThenByDescending(p => p.Id).ToListAsync();
        var ledger = await db.Ledger.AsNoTracking().Include(l => l.Partner).OrderByDescending(l => l.EntryDate).ThenByDescending(l => l.Id).ToListAsync();
        var rules = await ToleranceRulesAsync();

        var totalSources = bank.Count + plat.Count;
        var matchedSources = bank.Count(b => b.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched)
                           + plat.Count(p => p.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched);
        var matchRatePct = totalSources > 0 ? Math.Round(matchedSources * 100.0 / totalSources, 1) : 0.0;

        return new
        {
            summary = new
            {
                bankTotal = bank.Count,
                bankMatched = bank.Count(b => b.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched),
                bankUnmatched = bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched),
                platformTotal = plat.Count,
                platformMatched = plat.Count(p => p.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched),
                platformUnmatched = plat.Count(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched),
                ledgerTotal = ledger.Count,
                ledgerMatched = ledger.Count(l => l.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched),
                ledgerUnmatched = ledger.Count(l => l.MatchStatus == ThreeWayMatchStatus.Unmatched),
                disputedLines = bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Disputed) + plat.Count(p => p.MatchStatus == ThreeWayMatchStatus.Disputed),
                matchRatePct,
                totalVariance = bank.Sum(b => b.VarianceAmount)
            },
            bankLines = bank.Select(b => new
            {
                b.Id, b.BankCode, b.AccountNumber, b.TransactionDate, b.ValueDate, b.BankRefNo,
                b.PartnerId, b.PartnerCode, partnerName = b.Partner?.Name ?? b.CounterpartyName,
                b.Description, txDirection = (int)b.TxDirection, b.Amount, b.ParsedDocNo,
                matchStatus = (int)b.MatchStatus, matchStatusText = Ui.Match(b.MatchStatus).text, matchStatusCss = Ui.Match(b.MatchStatus).css,
                b.MatchedGroupCode, b.MatchedLedgerEntryId, b.MatchedCodLineId, b.VarianceAmount
            }),
            platformLines = plat.Select(p => new
            {
                p.Id, p.SourceType, p.PlatformCode, p.OrderCode, p.TrackingNo, p.PartnerId,
                partnerName = p.Partner?.Name, p.OrderDate, p.SettlementDate,
                p.GrossAmount, p.PlatformFee, p.TaxWithheld, p.NetPayoutAmount, p.BankRefNo,
                matchStatus = (int)p.MatchStatus, matchStatusText = Ui.Match(p.MatchStatus).text, matchStatusCss = Ui.Match(p.MatchStatus).css,
                p.MatchedGroupCode, p.MatchedBankLineId, p.MatchedLedgerEntryId, p.VarianceAmount, p.DiscrepancyReason
            }),
            ledgerLines = ledger.Select(l => new
            {
                l.Id, l.PartnerId, partnerCode = l.Partner?.Code, partnerName = l.Partner?.Name,
                l.EntryDate, l.DocNo, type = (int)l.Type, typeText = Ui.Ledger(l.Type),
                direction = l.Direction.ToString(), l.Amount, l.DueDate, l.ChannelCode, l.Note,
                matchStatus = (int)l.MatchStatus, matchStatusText = Ui.Match(l.MatchStatus).text, matchStatusCss = Ui.Match(l.MatchStatus).css,
                l.MatchGroupCode
            }),
            rules
        };
    }

    public async Task<ThreeWayRunResult> RunThreeWayMatchAsync(int? ruleId = null)
    {
        var rules = await db.MatchingToleranceRules.AsNoTracking().Where(r => r.IsActive).OrderBy(r => r.Priority).ToListAsync();
        MatchingToleranceRule PickRule(string scope)
        {
            if (ruleId.HasValue)
            {
                var explicitRule = rules.FirstOrDefault(r => r.Id == ruleId.Value);
                if (explicitRule != null) return explicitRule;
            }
            return rules.FirstOrDefault(r => string.Equals(r.Scope, scope, StringComparison.OrdinalIgnoreCase))
                ?? rules.FirstOrDefault(r => string.Equals(r.Scope, "All", StringComparison.OrdinalIgnoreCase))
                ?? rules.FirstOrDefault()
                ?? new MatchingToleranceRule { MaxAmountToleranceVnd = 5_000m, MaxPctTolerance = 0.5m, DateWindowDays = 3, AutoWriteOffFeeDiff = true, GlAccountCode = "6425" };
        }

        var bankPool = await db.BankStatementLines.Where(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();
        var platPool = await db.PlatformCodLines.Where(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();
        var ledgerPool = await db.Ledger.Where(l => l.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();
        var existingOpenRefs = (await db.DisputeTickets
            .Where(t => t.Status != DisputeStatus.Resolved && t.Status != DisputeStatus.WriteOff && t.RefDocNo != null)
            .Select(t => t.RefDocNo!)
            .ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        int exact = 0, tol = 0, disputed = 0, ticketsCreated = 0;
        decimal matchedValue = 0m, totalVariance = 0m;
        var groups = new List<string>();
        int seq = await db.BankStatementLines.AsNoTracking().CountAsync(b => b.MatchedGroupCode != null) + 1;

        bool WithinTolerance(decimal variance, decimal baseAmt, MatchingToleranceRule rule)
        {
            var absVar = Math.Abs(variance);
            if (absVar == 0m) return true;
            if (absVar <= rule.MaxAmountToleranceVnd) return true;
            if (rule.MaxPctTolerance > 0m && baseAmt > 0m)
            {
                var pct = absVar * 100m / baseAmt;
                if (pct <= rule.MaxPctTolerance) return true;
            }
            return false;
        }

        async Task CreateTicketForMismatchAsync(string channel, string refDoc, int? partnerId, string? partnerCode, string? partnerName, decimal variance, string reasonCode, string title, int? bankId, int? platId, int? ledgerId, string desc)
        {
            if (!existingOpenRefs.Add(refDoc)) return;
            var count = await db.DisputeTickets.AsNoTracking().CountAsync() + 1 + ticketsCreated;
            var tNo = $"DSP-{DateTime.Today:yyyyMM}-{count:D4}";
            while (db.DisputeTickets.Local.Any(d => d.TicketNo == tNo) || await db.DisputeTickets.AnyAsync(d => d.TicketNo == tNo))
            {
                count++;
                tNo = $"DSP-{DateTime.Today:yyyyMM}-{count:D4}";
            }
            var logJson = JsonSerializer.Serialize(new[]
            {
                new { at = DateTime.UtcNow, actor = "3-Way Matching Engine", action = "Tự động mở phiếu chênh lệch", fromStatus = (string?)null, toStatus = "Unmatched", note = desc }
            });
            db.DisputeTickets.Add(new DisputeTicket
            {
                TicketNo = tNo,
                Title = title,
                PartnerId = partnerId,
                PartnerCode = partnerCode,
                PartnerName = partnerName,
                SourceChannel = channel,
                RefDocNo = refDoc,
                BankLineId = bankId,
                PlatformCodLineId = platId,
                LedgerEntryId = ledgerId,
                DiscrepancyAmount = Math.Abs(variance),
                ReasonCode = reasonCode,
                Status = DisputeStatus.Unmatched,
                SlaDueAt = DateTime.UtcNow.AddHours(48),
                AssignedTo = "Chuyên viên Đối soát 3 Chiều",
                ActivityLogJson = logJson
            });
            ticketsCreated++;
        }

        // Pass 1: 3-Way (Platform/COD <-> Bank <-> Ledger)
        foreach (var plat in platPool.ToList())
        {
            var rule = PickRule(plat.SourceType);
            var bank = bankPool.FirstOrDefault(b =>
                (!string.IsNullOrWhiteSpace(plat.BankRefNo) && string.Equals(b.BankRefNo, plat.BankRefNo, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(b.ParsedDocNo) && string.Equals(b.ParsedDocNo, plat.OrderCode, StringComparison.OrdinalIgnoreCase)) ||
                b.Description.Contains(plat.OrderCode, StringComparison.OrdinalIgnoreCase) ||
                (b.PartnerId.HasValue && plat.PartnerId.HasValue && b.PartnerId == plat.PartnerId &&
                 Math.Abs((b.TransactionDate.Date - plat.SettlementDate.Date).Days) <= rule.DateWindowDays &&
                 WithinTolerance(b.Amount - plat.NetPayoutAmount, plat.NetPayoutAmount, rule)));

            var ledger = ledgerPool.FirstOrDefault(l =>
                string.Equals(l.DocNo, plat.OrderCode, StringComparison.OrdinalIgnoreCase) ||
                (bank != null && !string.IsNullOrWhiteSpace(bank.ParsedDocNo) && string.Equals(l.DocNo, bank.ParsedDocNo, StringComparison.OrdinalIgnoreCase)) ||
                (plat.PartnerId.HasValue && l.PartnerId == plat.PartnerId && l.Type == LedgerType.Credit &&
                 Math.Abs((l.EntryDate.Date - plat.SettlementDate.Date).Days) <= rule.DateWindowDays &&
                 WithinTolerance(l.Amount - plat.NetPayoutAmount, plat.NetPayoutAmount, rule)));

            if (bank == null && ledger == null) continue;

            decimal variance = 0m;
            if (bank != null)
            {
                variance = Math.Abs(bank.Amount - plat.NetPayoutAmount);
                if (ledger != null)
                {
                    var expectedLedger = ledger.Type == LedgerType.Credit ? plat.NetPayoutAmount : plat.GrossAmount;
                    variance = Math.Max(variance, Math.Abs(ledger.Amount - expectedLedger));
                }
            }
            else if (ledger != null)
            {
                var expectedLedger = ledger.Type == LedgerType.Credit ? plat.NetPayoutAmount : plat.GrossAmount;
                variance = Math.Abs(ledger.Amount - expectedLedger);
            }

            if (variance == 0m || WithinTolerance(variance, plat.NetPayoutAmount, rule))
            {
                var status = variance == 0m ? ThreeWayMatchStatus.AutoMatched : ThreeWayMatchStatus.MatchedWithTolerance;
                var code = $"3W-{DateTime.Today:yyMMdd}-{seq++:D3}";
                groups.Add(code);

                plat.MatchStatus = status;
                plat.MatchedGroupCode = code;
                plat.VarianceAmount = variance;
                if (bank != null)
                {
                    plat.MatchedBankLineId = bank.Id;
                    bank.MatchStatus = status;
                    bank.MatchedGroupCode = code;
                    bank.MatchedCodLineId = plat.Id;
                    bank.VarianceAmount = variance;
                    bankPool.Remove(bank);
                }
                if (ledger != null)
                {
                    plat.MatchedLedgerEntryId = ledger.Id;
                    ledger.MatchStatus = status;
                    ledger.MatchGroupCode = code;
                    if (bank != null) bank.MatchedLedgerEntryId = ledger.Id;
                    ledgerPool.Remove(ledger);
                }

                if (status == ThreeWayMatchStatus.AutoMatched) exact++; else tol++;
                matchedValue += bank?.Amount ?? plat.NetPayoutAmount;
                totalVariance += variance;
            }
            else
            {
                // Out-of-tolerance mismatch -> Disputed + create DisputeTicket
                plat.MatchStatus = ThreeWayMatchStatus.Disputed;
                plat.VarianceAmount = variance;
                if (bank != null)
                {
                    bank.MatchStatus = ThreeWayMatchStatus.Disputed;
                    bank.VarianceAmount = variance;
                    bank.MatchedCodLineId = plat.Id;
                    plat.MatchedBankLineId = bank.Id;
                    bankPool.Remove(bank);
                }
                if (ledger != null)
                {
                    ledger.MatchStatus = ThreeWayMatchStatus.Disputed;
                    plat.MatchedLedgerEntryId = ledger.Id;
                    if (bank != null) bank.MatchedLedgerEntryId = ledger.Id;
                    ledgerPool.Remove(ledger);
                }
                disputed++;
                totalVariance += variance;

                var partner = plat.PartnerId.HasValue ? await db.Partners.FirstOrDefaultAsync(p => p.Id == plat.PartnerId.Value) : null;
                var reasonCode = plat.SourceType == "COD" ? "MISSING_COD" : "FEE_DIFF";
                await CreateTicketForMismatchAsync(
                    plat.PlatformCode, plat.OrderCode, plat.PartnerId, partner?.Code, partner?.Name ?? plat.PlatformCode,
                    variance, reasonCode,
                    $"Lệch đối soát 3 chiều {plat.PlatformCode} ({plat.OrderCode}) — Chênh {variance:N0}đ",
                    bank?.Id, plat.Id, ledger?.Id,
                    $"Vượt ngưỡng dung sai ({rule.MaxAmountToleranceVnd:N0}đ / {rule.MaxPctTolerance}%): thực lệch {variance:N0}đ.");
            }
        }

        // Pass 2: 2-Way (Bank 112 <-> Ledger) for direct B2B/Dealer transfers
        var bankRule = PickRule("Bank");
        foreach (var bank in bankPool.ToList())
        {
            var ledger = ledgerPool.FirstOrDefault(l =>
                (!string.IsNullOrWhiteSpace(bank.ParsedDocNo) && string.Equals(l.DocNo, bank.ParsedDocNo, StringComparison.OrdinalIgnoreCase)) ||
                (bank.PartnerId.HasValue && l.PartnerId == bank.PartnerId &&
                 Math.Abs((bank.TransactionDate.Date - l.EntryDate.Date).Days) <= Math.Max(bankRule.DateWindowDays, 30) &&
                 WithinTolerance(bank.Amount - l.Amount, l.Amount, bankRule)));

            if (ledger == null) continue;

            var variance = Math.Abs(bank.Amount - ledger.Amount);
            if (variance == 0m || WithinTolerance(variance, ledger.Amount, bankRule))
            {
                var status = variance == 0m ? ThreeWayMatchStatus.AutoMatched : ThreeWayMatchStatus.MatchedWithTolerance;
                var code = $"3W-{DateTime.Today:yyMMdd}-{seq++:D3}";
                groups.Add(code);

                bank.MatchStatus = status;
                bank.MatchedGroupCode = code;
                bank.MatchedLedgerEntryId = ledger.Id;
                bank.VarianceAmount = variance;

                ledger.MatchStatus = status;
                ledger.MatchGroupCode = code;
                ledgerPool.Remove(ledger);

                if (status == ThreeWayMatchStatus.AutoMatched) exact++; else tol++;
                matchedValue += bank.Amount;
                totalVariance += variance;
            }
            else
            {
                bank.MatchStatus = ThreeWayMatchStatus.Disputed;
                bank.VarianceAmount = variance;
                bank.MatchedLedgerEntryId = ledger.Id;
                ledger.MatchStatus = ThreeWayMatchStatus.Disputed;
                ledgerPool.Remove(ledger);
                disputed++;
                totalVariance += variance;

                var partner = bank.PartnerId.HasValue ? await db.Partners.FirstOrDefaultAsync(p => p.Id == bank.PartnerId.Value) : null;
                await CreateTicketForMismatchAsync(
                    "Bank", bank.BankRefNo, bank.PartnerId, bank.PartnerCode ?? partner?.Code, partner?.Name ?? bank.CounterpartyName,
                    variance, "SHORT_PAY",
                    $"Lệch sao kê NH {bank.BankCode} ({bank.BankRefNo}) vs Sổ cái {ledger.DocNo}",
                    bank.Id, null, ledger.Id,
                    $"Số tiền sao kê {bank.Amount:N0}đ khác bút toán {ledger.Amount:N0}đ (vượt dung sai).");
            }
        }

        await db.SaveChangesAsync();

        var remBank = await db.BankStatementLines.AsNoTracking().CountAsync(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched);
        var remPlat = await db.PlatformCodLines.AsNoTracking().CountAsync(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched);
        var remLedg = await db.Ledger.AsNoTracking().CountAsync(l => l.MatchStatus == ThreeWayMatchStatus.Unmatched);

        return new ThreeWayRunResult(exact, tol, disputed, ticketsCreated, matchedValue, totalVariance, remBank, remPlat, remLedg, groups);
    }

    public async Task<(bool ok, string msg, string? groupCode)> ManualMatchAsync(int? bankLineId, int? platformLineId, int? ledgerEntryId, string? note)
    {
        var bank = bankLineId.HasValue ? await db.BankStatementLines.FirstOrDefaultAsync(b => b.Id == bankLineId.Value) : null;
        var plat = platformLineId.HasValue ? await db.PlatformCodLines.FirstOrDefaultAsync(p => p.Id == platformLineId.Value) : null;
        var ledg = ledgerEntryId.HasValue ? await db.Ledger.FirstOrDefaultAsync(l => l.Id == ledgerEntryId.Value) : null;

        int picked = (bank != null ? 1 : 0) + (plat != null ? 1 : 0) + (ledg != null ? 1 : 0);
        if (picked < 2) return (false, "Cần chọn ít nhất 2 nguồn chứng từ để khớp thủ công.", null);

        var code = $"3W-MAN-{DateTime.UtcNow:yyMMddHHmmss}";
        var amounts = new List<decimal>();
        if (bank != null) amounts.Add(bank.Amount);
        if (plat != null) amounts.Add(plat.NetPayoutAmount);
        if (ledg != null) amounts.Add(ledg.Amount);
        var variance = amounts.Max() - amounts.Min();

        if (bank != null)
        {
            bank.MatchStatus = ThreeWayMatchStatus.ManualMatched;
            bank.MatchedGroupCode = code;
            bank.MatchedCodLineId = plat?.Id;
            bank.MatchedLedgerEntryId = ledg?.Id;
            bank.VarianceAmount = variance;
        }
        if (plat != null)
        {
            plat.MatchStatus = ThreeWayMatchStatus.ManualMatched;
            plat.MatchedGroupCode = code;
            plat.MatchedBankLineId = bank?.Id;
            plat.MatchedLedgerEntryId = ledg?.Id;
            plat.VarianceAmount = variance;
            if (!string.IsNullOrWhiteSpace(note)) plat.DiscrepancyReason = note;
        }
        if (ledg != null)
        {
            ledg.MatchStatus = ThreeWayMatchStatus.ManualMatched;
            ledg.MatchGroupCode = code;
        }

        await db.SaveChangesAsync();
        return (true, $"Đã khớp thủ công nhóm {code} (chênh lệch {variance:N0}đ).", code);
    }

    public async Task<(bool ok, string msg)> UnmatchGroupAsync(string groupCode)
    {
        if (string.IsNullOrWhiteSpace(groupCode)) return (false, "Cần mã nhóm khớp lệnh.");
        var banks = await db.BankStatementLines.Where(b => b.MatchedGroupCode == groupCode).ToListAsync();
        var plats = await db.PlatformCodLines.Where(p => p.MatchedGroupCode == groupCode).ToListAsync();
        var ledgs = await db.Ledger.Where(l => l.MatchGroupCode == groupCode).ToListAsync();
        if (banks.Count + plats.Count + ledgs.Count == 0) return (false, "Không tìm thấy nhóm khớp lệnh.");

        foreach (var b in banks) { b.MatchStatus = ThreeWayMatchStatus.Unmatched; b.MatchedGroupCode = null; b.MatchedCodLineId = null; b.MatchedLedgerEntryId = null; b.VarianceAmount = 0; }
        foreach (var p in plats) { p.MatchStatus = ThreeWayMatchStatus.Unmatched; p.MatchedGroupCode = null; p.MatchedBankLineId = null; p.MatchedLedgerEntryId = null; p.VarianceAmount = 0; }
        foreach (var l in ledgs) { l.MatchStatus = ThreeWayMatchStatus.Unmatched; l.MatchGroupCode = null; }
        await db.SaveChangesAsync();
        return (true, $"Đã hủy khớp nhóm {groupCode}.");
    }

    // ── Dispute Ticket Workflow ─────────────────────────────────────────────
    public async Task<List<DisputeTicket>> DisputesAsync(DisputeStatus? status = null, string? q = null)
    {
        var query = db.DisputeTickets.AsNoTracking().Include(d => d.Partner).AsQueryable();
        if (status.HasValue) query = query.Where(d => d.Status == status.Value);
        var list = await query.OrderByDescending(d => d.UpdatedAt).ThenByDescending(d => d.Id).ToListAsync();
        if (string.IsNullOrWhiteSpace(q)) return list;
        var k = q.Trim();
        return list.Where(d =>
            d.TicketNo.Contains(k, StringComparison.OrdinalIgnoreCase) ||
            d.Title.Contains(k, StringComparison.OrdinalIgnoreCase) ||
            (d.PartnerName?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false) ||
            (d.RefDocNo?.Contains(k, StringComparison.OrdinalIgnoreCase) ?? false) ||
            d.SourceChannel.Contains(k, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public Task<DisputeTicket?> GetDisputeAsync(int id) =>
        db.DisputeTickets.Include(d => d.Partner).FirstOrDefaultAsync(d => d.Id == id);

    public async Task<(bool ok, string msg, DisputeTicket? ticket)> CreateDisputeAsync(DisputeTicket ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket.Title)) return (false, "Cần tiêu đề phiếu tranh chấp.", null);
        if (ticket.DiscrepancyAmount < 0) return (false, "Giá trị chênh lệch không hợp lệ.", null);

        var cnt = await db.DisputeTickets.AsNoTracking().CountAsync() + 1;
        ticket.TicketNo = string.IsNullOrWhiteSpace(ticket.TicketNo)
            ? $"DSP-{DateTime.Today:yyyyMM}-{cnt:D4}"
            : ticket.TicketNo.Trim().ToUpperInvariant();
        if (await db.DisputeTickets.AnyAsync(d => d.TicketNo == ticket.TicketNo))
            ticket.TicketNo = $"DSP-{DateTime.UtcNow:yyMMddHHmmss}";

        if (ticket.PartnerId.HasValue)
        {
            var partner = await db.Partners.FirstOrDefaultAsync(p => p.Id == ticket.PartnerId.Value);
            if (partner != null) { ticket.PartnerCode = partner.Code; ticket.PartnerName = partner.Name; }
        }

        if (ticket.SlaDueAt == default) ticket.SlaDueAt = DateTime.UtcNow.AddHours(48);
        ticket.Status = DisputeStatus.Unmatched;
        ticket.CreatedAt = DateTime.UtcNow;
        ticket.UpdatedAt = DateTime.UtcNow;
        ticket.ActivityLogJson = JsonSerializer.Serialize(new[]
        {
            new { at = DateTime.UtcNow, actor = ticket.AssignedTo ?? "Kế toán Đối soát", action = "Khởi tạo phiếu lệch", fromStatus = (string?)null, toStatus = "Unmatched", note = ticket.ResolutionNote ?? ticket.Title }
        });
        db.DisputeTickets.Add(ticket);
        await db.SaveChangesAsync();
        return (true, $"Đã tạo phiếu tranh chấp {ticket.TicketNo}.", ticket);
    }

    public async Task<(bool ok, string msg, DisputeTicket? ticket)> UpdateDisputeAsync(int id, DisputeTicket ticket)
    {
        var ex = await db.DisputeTickets.FirstOrDefaultAsync(d => d.Id == id);
        if (ex == null) return (false, "Không tìm thấy phiếu tranh chấp.", null);
        if (string.IsNullOrWhiteSpace(ticket.Title)) return (false, "Cần tiêu đề phiếu tranh chấp.", null);
        ex.Title = ticket.Title.Trim();
        ex.SourceChannel = string.IsNullOrWhiteSpace(ticket.SourceChannel) ? ex.SourceChannel : ticket.SourceChannel;
        ex.RefDocNo = ticket.RefDocNo;
        ex.DiscrepancyAmount = Math.Max(0, ticket.DiscrepancyAmount);
        ex.ReasonCode = string.IsNullOrWhiteSpace(ticket.ReasonCode) ? ex.ReasonCode : ticket.ReasonCode;
        ex.AssignedTo = ticket.AssignedTo;
        ex.PartnerId = ticket.PartnerId;
        if (ticket.PartnerId.HasValue)
        {
            var p = await db.Partners.FirstOrDefaultAsync(x => x.Id == ticket.PartnerId.Value);
            if (p != null) { ex.PartnerCode = p.Code; ex.PartnerName = p.Name; }
        }
        ex.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật phiếu tranh chấp.", ex);
    }

    public async Task<(bool ok, string msg)> DeleteDisputeAsync(int id)
    {
        var ex = await db.DisputeTickets.FirstOrDefaultAsync(d => d.Id == id);
        if (ex == null) return (false, "Không tìm thấy phiếu tranh chấp.");
        db.DisputeTickets.Remove(ex);
        await db.SaveChangesAsync();
        return (true, $"Đã xóa phiếu {ex.TicketNo}.");
    }

    private static readonly Dictionary<DisputeStatus, DisputeStatus[]> _disputeTransitions = new()
    {
        [DisputeStatus.Unmatched] = new[] { DisputeStatus.Investigating, DisputeStatus.Disputed },
        [DisputeStatus.Investigating] = new[] { DisputeStatus.Disputed, DisputeStatus.Resolved, DisputeStatus.WriteOff },
        [DisputeStatus.Disputed] = new[] { DisputeStatus.Investigating, DisputeStatus.Resolved, DisputeStatus.WriteOff },
        [DisputeStatus.Resolved] = new[] { DisputeStatus.Investigating }
    };

    public async Task<(bool ok, string msg, DisputeTicket? ticket)> TransitionDisputeAsync(
        int id, DisputeStatus toStatus, string? note, string? writeOffGlCode, string? actor)
    {
        var ex = await db.DisputeTickets.FirstOrDefaultAsync(d => d.Id == id);
        if (ex == null) return (false, "Không tìm thấy phiếu tranh chấp.", null);
        if (!_disputeTransitions.TryGetValue(ex.Status, out var allowed) || !allowed.Contains(toStatus))
            return (false, $"Không thể chuyển trạng thái {ex.Status} → {toStatus}.", ex);

        if (toStatus == DisputeStatus.WriteOff && string.IsNullOrWhiteSpace(writeOffGlCode))
            return (false, "Cần chọn mã tài khoản kế toán (VD: 6425, 811, 6418) khi xử lý Write-Off.", ex);

        var fromStatus = ex.Status;
        ex.Status = toStatus;
        ex.UpdatedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(note)) ex.ResolutionNote = note.Trim();
        if (toStatus == DisputeStatus.WriteOff) ex.WriteOffGlCode = writeOffGlCode!.Trim().ToUpperInvariant();
        if (toStatus is DisputeStatus.Resolved or DisputeStatus.WriteOff) ex.ResolvedAt = DateTime.UtcNow;
        else ex.ResolvedAt = null;

        AppendDisputeLog(ex, actor ?? "Kế toán Đối soát", $"Chuyển {fromStatus} → {toStatus}", fromStatus.ToString(), toStatus.ToString(),
            note ?? (toStatus == DisputeStatus.WriteOff ? $"Hạch toán TK {ex.WriteOffGlCode}" : ""));

        // Sync linked 3-way line statuses on closure
        if (toStatus is DisputeStatus.Resolved or DisputeStatus.WriteOff)
        {
            if (ex.BankLineId.HasValue)
            {
                var bl = await db.BankStatementLines.FirstOrDefaultAsync(b => b.Id == ex.BankLineId.Value);
                if (bl != null && bl.MatchStatus == ThreeWayMatchStatus.Disputed)
                    bl.MatchStatus = ThreeWayMatchStatus.ManualMatched;
            }
            if (ex.PlatformCodLineId.HasValue)
            {
                var pl = await db.PlatformCodLines.FirstOrDefaultAsync(p => p.Id == ex.PlatformCodLineId.Value);
                if (pl != null && pl.MatchStatus == ThreeWayMatchStatus.Disputed)
                    pl.MatchStatus = ThreeWayMatchStatus.ManualMatched;
            }
            if (ex.LedgerEntryId.HasValue)
            {
                var le = await db.Ledger.FirstOrDefaultAsync(l => l.Id == ex.LedgerEntryId.Value);
                if (le != null && le.MatchStatus == ThreeWayMatchStatus.Disputed)
                    le.MatchStatus = ThreeWayMatchStatus.ManualMatched;
            }
        }

        await db.SaveChangesAsync();
        return (true, $"Đã chuyển phiếu {ex.TicketNo} sang {Ui.Dispute(toStatus).text}.", ex);
    }

    public async Task<(bool ok, string msg, DisputeTicket? ticket)> AddDisputeCommentAsync(int id, string note, string? actor)
    {
        if (string.IsNullOrWhiteSpace(note)) return (false, "Cần nhập nội dung trao đổi.", null);
        var ex = await db.DisputeTickets.FirstOrDefaultAsync(d => d.Id == id);
        if (ex == null) return (false, "Không tìm thấy phiếu tranh chấp.", null);
        ex.UpdatedAt = DateTime.UtcNow;
        AppendDisputeLog(ex, actor ?? "Kế toán Đối soát", "Ghi chú xử lý", ex.Status.ToString(), ex.Status.ToString(), note.Trim());
        await db.SaveChangesAsync();
        return (true, "Đã thêm nhật ký xử lý.", ex);
    }

    private static void AppendDisputeLog(DisputeTicket ticket, string actor, string action, string? fromSt, string toSt, string note)
    {
        List<object> logs;
        try
        {
            logs = JsonSerializer.Deserialize<List<object>>(ticket.ActivityLogJson) ?? new List<object>();
        }
        catch
        {
            logs = new List<object>();
        }
        logs.Add(new { at = DateTime.UtcNow, actor, action, fromStatus = fromSt, toStatus = toSt, note });
        ticket.ActivityLogJson = JsonSerializer.Serialize(logs);
    }

    // ── Orgs CRUD ───────────────────────────────────────────────────────────
    public Task<List<Org>> OrgsAsync() => db.Orgs.AsNoTracking().OrderBy(o => o.CreatedAt).ToListAsync();

    public async Task<(bool ok, string msg, Org? org)> CreateOrgAsync(Org o)
    {
        if (string.IsNullOrWhiteSpace(o.Name)) return (false, "Cần tên đơn vị / tổ chức.", null);
        var org = new Org
        {
            Code = string.IsNullOrWhiteSpace(o.Code) ? "ORG-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant() : o.Code.Trim().ToUpperInvariant(),
            Name = o.Name.Trim(),
            TaxCode = o.TaxCode?.Trim(),
            Address = o.Address?.Trim(),
            Phone = o.Phone?.Trim(),
            Email = o.Email?.Trim(),
            AccountingStandard = string.IsNullOrWhiteSpace(o.AccountingStandard) ? "TT200" : o.AccountingStandard.Trim().ToUpperInvariant(),
            DefaultCurrency = string.IsNullOrWhiteSpace(o.DefaultCurrency) ? "VND" : o.DefaultCurrency.Trim().ToUpperInvariant(),
            LegalRepName = o.LegalRepName?.Trim(),
            ApiKey = "rec_" + Guid.NewGuid().ToString("N"),
            IsActive = true
        };
        db.Orgs.Add(org);
        await db.SaveChangesAsync();
        return (true, $"Đã tạo tổ chức {org.Name}.", org);
    }

    public async Task<(bool ok, string msg, Org? org)> UpdateOrgAsync(Guid id, Org o)
    {
        var ex = await db.Orgs.FirstOrDefaultAsync(x => x.Id == id);
        if (ex == null) return (false, "Không tìm thấy tổ chức.", null);
        if (string.IsNullOrWhiteSpace(o.Name)) return (false, "Cần tên đơn vị / tổ chức.", null);
        ex.Code = string.IsNullOrWhiteSpace(o.Code) ? ex.Code : o.Code.Trim().ToUpperInvariant();
        ex.Name = o.Name.Trim();
        ex.TaxCode = o.TaxCode?.Trim();
        ex.Address = o.Address?.Trim();
        ex.Phone = o.Phone?.Trim();
        ex.Email = o.Email?.Trim();
        ex.AccountingStandard = string.IsNullOrWhiteSpace(o.AccountingStandard) ? ex.AccountingStandard : o.AccountingStandard.Trim().ToUpperInvariant();
        ex.DefaultCurrency = string.IsNullOrWhiteSpace(o.DefaultCurrency) ? ex.DefaultCurrency : o.DefaultCurrency.Trim().ToUpperInvariant();
        ex.LegalRepName = o.LegalRepName?.Trim();
        ex.IsActive = o.IsActive;
        await db.SaveChangesAsync();
        return (true, "Đã cập nhật tổ chức.", ex);
    }

    public async Task<(bool ok, string msg)> DeleteOrgAsync(Guid id)
    {
        if (id == TenantContext.DefaultOrgId) return (false, "Không thể xóa đơn vị mặc định của hệ thống.");
        var ex = await db.Orgs.FirstOrDefaultAsync(x => x.Id == id);
        if (ex == null) return (false, "Không tìm thấy tổ chức.");
        db.Orgs.Remove(ex);
        await db.SaveChangesAsync();
        return (true, "Đã xóa tổ chức.");
    }

    public async Task<(bool ok, string msg, Org? org)> RotateOrgKeyAsync(Guid id)
    {
        var ex = await db.Orgs.FirstOrDefaultAsync(x => x.Id == id);
        if (ex == null) return (false, "Không tìm thấy tổ chức.", null);
        ex.ApiKey = "rec_" + Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync();
        return (true, "Đã xoay vòng API Key mới.", ex);
    }

    // ── Reconciliation BI Report ────────────────────────────────────────────
    public async Task<object> GetReconBiAsync()
    {
        var aging = await GetAgingReportAsync(DateTime.Today);
        var bank = await db.BankStatementLines.AsNoTracking().ToListAsync();
        var plat = await db.PlatformCodLines.AsNoTracking().ToListAsync();
        var ledger = await db.Ledger.AsNoTracking().ToListAsync();
        var disputes = await db.DisputeTickets.AsNoTracking().ToListAsync();
        var stmts = await db.Statements.AsNoTracking().ToListAsync();

        bool IsMatched(ThreeWayMatchStatus s) =>
            s is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched;

        int totalThreeWay = bank.Count + plat.Count + ledger.Count;
        int matchedThreeWay = bank.Count(b => IsMatched(b.MatchStatus)) + plat.Count(p => IsMatched(p.MatchStatus)) + ledger.Count(l => IsMatched(l.MatchStatus));
        double matchRatePct = totalThreeWay > 0 ? Math.Round(matchedThreeWay * 100.0 / totalThreeWay, 1) : 0.0;

        var openDisputes = disputes.Where(d => d.Status is not DisputeStatus.Resolved and not DisputeStatus.WriteOff).ToList();
        var closedDisputes = disputes.Where(d => d.Status is DisputeStatus.Resolved or DisputeStatus.WriteOff).ToList();
        var slaCompliantClosed = closedDisputes.Count(d => !d.ResolvedAt.HasValue || d.ResolvedAt.Value <= d.SlaDueAt);
        double slaResolutionRatePct = disputes.Count > 0 ? Math.Round(closedDisputes.Count * 100.0 / disputes.Count, 1) : 100.0;
        double avgResHours = closedDisputes.Count > 0
            ? Math.Round(closedDisputes.Average(d => Math.Max(1.0, ((d.ResolvedAt ?? d.UpdatedAt) - d.CreatedAt).TotalHours)), 1)
            : 0.0;

        var sourceBreakdown = new List<object>
        {
            new
            {
                source = "Ngân hàng 112",
                total = bank.Count,
                matched = bank.Count(b => IsMatched(b.MatchStatus)),
                unmatched = bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched),
                disputed = bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Disputed),
                matchPct = bank.Count > 0 ? Math.Round(bank.Count(b => IsMatched(b.MatchStatus)) * 100.0 / bank.Count, 1) : 0.0,
                totalValue = bank.Sum(b => b.Amount),
                varianceValue = bank.Sum(b => b.VarianceAmount)
            }
        };

        foreach (var g in plat.GroupBy(p => p.PlatformCode).OrderBy(g => g.Key))
        {
            var items = g.ToList();
            int m = items.Count(p => IsMatched(p.MatchStatus));
            sourceBreakdown.Add(new
            {
                source = g.Key,
                total = items.Count,
                matched = m,
                unmatched = items.Count(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched),
                disputed = items.Count(p => p.MatchStatus == ThreeWayMatchStatus.Disputed),
                matchPct = items.Count > 0 ? Math.Round(m * 100.0 / items.Count, 1) : 0.0,
                totalValue = items.Sum(p => p.NetPayoutAmount),
                varianceValue = items.Sum(p => p.VarianceAmount)
            });
        }

        sourceBreakdown.Add(new
        {
            source = "Sổ cái ERP",
            total = ledger.Count,
            matched = ledger.Count(l => IsMatched(l.MatchStatus)),
            unmatched = ledger.Count(l => l.MatchStatus == ThreeWayMatchStatus.Unmatched),
            disputed = ledger.Count(l => l.MatchStatus == ThreeWayMatchStatus.Disputed),
            matchPct = ledger.Count > 0 ? Math.Round(ledger.Count(l => IsMatched(l.MatchStatus)) * 100.0 / ledger.Count, 1) : 0.0,
            totalValue = ledger.Sum(l => l.Amount),
            varianceValue = 0m
        });

        var discrepancyByChannel = openDisputes
            .GroupBy(d => d.SourceChannel)
            .Select(g => new
            {
                channel = g.Key,
                ticketCount = g.Count(),
                discrepancyValue = g.Sum(x => x.DiscrepancyAmount),
                breachedCount = g.Count(x => x.SlaDueAt < DateTime.UtcNow)
            })
            .OrderByDescending(x => x.discrepancyValue)
            .ToList();

        var disputePipeline = Enum.GetValues<DisputeStatus>().Select(st => new
        {
            status = (int)st,
            label = Ui.Dispute(st).text,
            css = Ui.Dispute(st).css,
            count = disputes.Count(d => d.Status == st),
            amount = disputes.Where(d => d.Status == st).Sum(d => d.DiscrepancyAmount)
        }).ToList();

        var agingRiskDistribution = new[]
        {
            new { bucket = "Trong hạn", ar = aging.ArSummary.Current, ap = aging.ApSummary.Current, color = "#059669" },
            new { bucket = "0–30 ngày", ar = aging.ArSummary.B0_30, ap = aging.ApSummary.B0_30, color = "#0284c7" },
            new { bucket = "31–60 ngày", ar = aging.ArSummary.B31_60, ap = aging.ApSummary.B31_60, color = "#d97706" },
            new { bucket = "61–90 ngày", ar = aging.ArSummary.B61_90, ap = aging.ApSummary.B61_90, color = "#f97316" },
            new { bucket = ">90 ngày", ar = aging.ArSummary.Over90, ap = aging.ApSummary.Over90, color = "#dc2626" }
        };

        return new
        {
            summary = new
            {
                matchRatePct,
                totalThreeWayLines = totalThreeWay,
                matchedThreeWayLines = matchedThreeWay,
                openArExposure = aging.ArSummary.TotalBalance,
                openApExposure = aging.ApSummary.TotalBalance,
                netExposure = aging.ArSummary.TotalBalance - aging.ApSummary.TotalBalance,
                arOverdueTotal = aging.ArSummary.OverdueTotal,
                tt48ProvisionTotal = aging.ArSummary.Tt48ProvisionTotal,
                unresolvedDiscrepancyValue = openDisputes.Sum(d => d.DiscrepancyAmount),
                openDisputeCount = openDisputes.Count,
                disputeTotalCount = disputes.Count,
                disputeResolvedCount = closedDisputes.Count,
                disputeSlaResolutionRatePct = slaResolutionRatePct,
                slaCompliantClosed,
                avgResolutionHours = avgResHours,
                statementsTotal = stmts.Count,
                statementsConfirmedOrClosed = stmts.Count(s => s.Status is StatementStatus.Confirmed or StatementStatus.Closed)
            },
            sourceBreakdown,
            agingRiskDistribution,
            tt48Tiers = aging.Tt48Tiers,
            discrepancyByChannel,
            disputePipeline
        };
    }

    public async Task<object> GetWorkflowSummaryAsync()
    {
        var partnersCount = await db.Partners.AsNoTracking().CountAsync();
        var bankAccountsCount = await db.BankAccounts.AsNoTracking().CountAsync();
        var channelsCount = await db.MarketplaceChannels.AsNoTracking().CountAsync() + await db.ShippingCarriers.AsNoTracking().CountAsync();
        var importBatchesCount = await db.ImportBatches.AsNoTracking().CountAsync();

        var bank = await db.BankStatementLines.AsNoTracking().ToListAsync();
        var plat = await db.PlatformCodLines.AsNoTracking().ToListAsync();
        var ledger = await db.Ledger.AsNoTracking().ToListAsync();

        static bool IsMatched(ThreeWayMatchStatus s) =>
            s is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched;

        int totalThreeWay = bank.Count + plat.Count + ledger.Count;
        int matchedThreeWay = bank.Count(b => IsMatched(b.MatchStatus))
                            + plat.Count(p => IsMatched(p.MatchStatus))
                            + ledger.Count(l => IsMatched(l.MatchStatus));
        int unmatchedThreeWay = bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched)
                              + plat.Count(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched)
                              + ledger.Count(l => l.MatchStatus == ThreeWayMatchStatus.Unmatched);
        double matchRatePct = totalThreeWay > 0 ? Math.Round(matchedThreeWay * 100.0 / totalThreeWay, 1) : 100.0;

        var openDisputes = await db.DisputeTickets.AsNoTracking()
            .Where(d => d.Status != DisputeStatus.Resolved && d.Status != DisputeStatus.WriteOff)
            .ToListAsync();

        var pendingStatements = await db.Statements.AsNoTracking().CountAsync(s => s.Status == StatementStatus.Draft || s.Status == StatementStatus.Sent || s.Status == StatementStatus.Disputed);
        var pendingNetting = await db.NettingBatches.AsNoTracking().CountAsync(n => n.Status != "Approved" && n.Status != "Executed");
        var aging = await GetAgingReportAsync(DateTime.Today);
        var overduePartners = aging.ArRows.Count(r => r.OverdueTotal > 0);

        return new
        {
            partnersCount,
            bankAccountsCount,
            channelsCount,
            importBatchesCount,
            totalSourceLines = bank.Count + plat.Count,
            totalThreeWayLines = totalThreeWay,
            matchedThreeWayLines = matchedThreeWay,
            unmatchedThreeWayLines = unmatchedThreeWay,
            matchRatePct,
            openDisputesCount = openDisputes.Count,
            unresolvedVarianceVnd = openDisputes.Sum(d => Math.Abs(d.DiscrepancyAmount)),
            pendingStatementsCount = pendingStatements,
            pendingNettingCount = pendingNetting,
            overduePartnersCount = overduePartners,
            tt48ProvisionTotal = aging.ArSummary.Tt48ProvisionTotal
        };
    }
}
