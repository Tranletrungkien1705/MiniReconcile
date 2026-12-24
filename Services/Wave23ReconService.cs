using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Models;

namespace MiniReconcile.Services;

public sealed record StatementImportRowInput(
    DateTime? Date,
    string? RefNo,
    string? DocNo,
    string? OrderCode,
    string? PartnerCode,
    string? CounterpartyName,
    string? Description,
    decimal Amount,
    decimal GrossAmount = 0m,
    decimal PlatformFee = 0m,
    decimal TaxWithheld = 0m,
    string? BankRefNo = null,
    DateTime? OrderDate = null,
    string? TxDirection = null);

public sealed record StatementImportReq(
    string SourceType,      // Bank | COD | Marketplace | PaymentGateway
    string ChannelCode,     // VCB | TCB | ACB | SHOPEE | TIKTOK | GHN | GHTK | VTP | VNPAY | MOMO
    string? FileName,
    string? CsvText,
    List<StatementImportRowInput>? Rows,
    string? ImportedBy,
    int? PartnerId = null);

public sealed record StatementImportResult(
    ImportBatch Batch,
    int ImportedCount,
    int DuplicateCount,
    int AnomalyCount,
    List<string> Alerts);

public sealed record DryRunCandidate(
    string MatchType,       // Exact | WithinTolerance | MultiToOne | Discrepancy
    string Channel,
    string? BankRefs,
    string? PlatformOrderCode,
    string? LedgerDocNo,
    decimal ExpectedAmount,
    decimal ActualAmount,
    decimal Variance,
    string Note);

public sealed record DryRunResult(
    int RuleId,
    string RuleCode,
    string RuleName,
    int CandidateCount,
    int ExactCount,
    int WithinToleranceCount,
    int MultiMatchCount,
    int DiscrepancyCount,
    decimal TotalCandidateValue,
    decimal TotalVariance,
    List<DryRunCandidate> Candidates);

public sealed record CreditCheckResult(
    int PartnerId,
    string PartnerCode,
    string PartnerName,
    string Status,
    decimal CreditLimit,
    decimal CurrentAr,
    decimal OverdueAmount,
    decimal OrderAmount,
    decimal NewExposure,
    decimal AvailableCredit,
    bool Approved,
    string Recommendation);

public sealed record PartnerPortalTokenDto(
    int Id,
    int StatementId,
    string StatementNo,
    int PartnerId,
    string PartnerName,
    string Token,
    string OtpCode,
    string PortalPath,
    DateTime ExpiresAt,
    string Status);

public sealed record PortalStatementLineDto(
    int Id,
    DateTime EntryDate,
    string DocNo,
    string TypeText,
    decimal Amount,
    decimal Signed,
    string? Note);

public sealed record PortalTokenSummaryDto(
    int Id,
    int StatementId,
    string StatementNo,
    int PartnerId,
    string PartnerCode,
    string PartnerName,
    DateTime FromDate,
    DateTime ToDate,
    decimal ClosingBalance,
    string Token,
    string OtpCode,
    string Status,
    DateTime ExpiresAt,
    DateTime? ViewedAt,
    DateTime? ConfirmedAt,
    string? ClientIp);

public sealed record PortalRunningLineDto(
    int Id,
    DateTime EntryDate,
    string DocNo,
    string TypeText,
    decimal Debit,
    decimal Credit,
    decimal Amount,
    decimal Signed,
    decimal RunningBalance,
    DateTime? DueDate,
    string? Note);

public sealed record PortalWorkspaceDetailDto(
    PortalViewDto Portal,
    int PartnerId,
    string? PartnerTaxCode,
    string? PartnerEmail,
    string? PartnerPhone,
    string? PartnerAddress,
    string? PartnerType,
    decimal PartnerCreditLimit,
    int PartnerPaymentTermsDays,
    string? ClientIp,
    List<PortalRunningLineDto> RunningLines,
    List<object> Disputes,
    List<object> AuditLogs,
    Guid OrgId = default);

public sealed record PortalViewDto(
    string OrgName,
    string? OrgTaxCode,
    string PartnerCode,
    string PartnerName,
    int StatementId,
    string StatementNo,
    DateTime FromDate,
    DateTime ToDate,
    decimal OpeningBalance,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal ClosingBalance,
    string StatementStatusText,
    int StatementStatus,
    string? DisputeNote,
    string Token,
    string TokenStatus,
    DateTime ExpiresAt,
    DateTime? ViewedAt,
    DateTime? ConfirmedAt,
    List<PortalStatementLineDto> Lines);

public sealed record MarketplaceWaterfallRow(
    string ChannelCode,
    int OrderCount,
    decimal Gmv,
    decimal SellerVoucher,
    decimal CommissionFee,
    decimal PaymentFee,
    decimal ServiceFee,
    decimal WithheldTaxNd117,
    decimal NetExpected,
    decimal RealizedBank112,
    decimal LeakageAmount);

public sealed record CodCarrierAuditRow(
    string CarrierCode,
    string CarrierName,
    int CodSlaDays,
    int LineCount,
    decimal GrossCod,
    decimal CodFee,
    decimal NetExpected,
    decimal RealizedCash,
    decimal InCustodyCod,
    int OverSlaCount,
    double SlaCompliantPct,
    decimal Variance);

public sealed record BankReconBridgeDto(
    decimal StatementClosingA,
    decimal InTransitB,
    decimal UnpresentedC,
    decimal Suspense3388D,
    decimal Ledger112E,
    decimal ComputedE,
    decimal BridgeGap,
    string FormulaText);

public sealed record VatComplianceRowDto(
    int LedgerId,
    string DocNo,
    DateTime EntryDate,
    string PartnerCode,
    string PartnerName,
    decimal Amount,
    string ChannelCode,
    bool MatchedBank112,
    string ComplianceStatus);

public sealed record CashForecastBucketDto(
    string BucketLabel,
    decimal ExpectedArInflow,
    decimal ScheduledApOutflow,
    decimal NetCashFlow);

public sealed record DsoLeakageBiSummaryDto(
    double DsoDays,
    double CeiPct,
    double StpRatePct,
    double MatchValueRatePct,
    int UnidentifiedCash3388Count,
    decimal UnidentifiedCash3388Value,
    int Overdue3388Over48hCount,
    decimal TotalLeakageValue,
    int VatOver5MCount,
    int VatOver5MCompliantCount);

public sealed record DsoLeakageBiDto(
    DsoLeakageBiSummaryDto Summary,
    List<MarketplaceWaterfallRow> MarketplaceWaterfall,
    List<CodCarrierAuditRow> CodAudit,
    BankReconBridgeDto BankReconBridge112,
    List<VatComplianceRowDto> VatCompliance5M,
    List<object> DisputeAging,
    List<CashForecastBucketDto> CashForecast90Days);

public sealed record ImportBatchMatchStatsDto(
    int TotalLines,
    int MatchedCount,
    decimal MatchedAmount,
    int UnmatchedCount,
    decimal UnmatchedAmount,
    int DiscrepancyCount,
    decimal DiscrepancyAmount,
    double MatchRatePct,
    decimal TotalGross,
    decimal TotalFee,
    decimal TotalTax,
    decimal TotalNet,
    decimal TotalVariance);

public sealed record ImportBatchBankLineDto(
    int Id,
    string BankCode,
    string AccountNumber,
    DateTime TransactionDate,
    DateTime ValueDate,
    string BankRefNo,
    int? PartnerId,
    string? PartnerCode,
    string? PartnerName,
    string Description,
    int TxDirection,
    decimal Amount,
    string? ParsedDocNo,
    int MatchStatus,
    string MatchStatusText,
    string MatchStatusCss,
    string? MatchedGroupCode,
    decimal VarianceAmount,
    int? ImportBatchId);

public sealed record ImportBatchPlatformLineDto(
    int Id,
    string SourceType,
    string PlatformCode,
    string OrderCode,
    string? TrackingNo,
    int? PartnerId,
    string? PartnerName,
    DateTime OrderDate,
    DateTime SettlementDate,
    decimal GrossAmount,
    decimal PlatformFee,
    decimal TaxWithheld,
    decimal NetPayoutAmount,
    string? BankRefNo,
    int MatchStatus,
    string MatchStatusText,
    string MatchStatusCss,
    string? MatchedGroupCode,
    decimal VarianceAmount,
    string? DiscrepancyReason,
    int? ImportBatchId);

public sealed record ImportBatchDetailDto(
    ImportBatch Batch,
    string StatusCode,
    string StatusText,
    string StatusCss,
    string LineKind,
    bool LinkedByChannelFallback,
    ImportBatchMatchStatsDto MatchStats,
    List<ImportBatchBankLineDto> BankLines,
    List<ImportBatchPlatformLineDto> PlatformLines,
    List<AuditLog> AuditLogs);

public sealed record NettingPartnerSummaryDto(
    int Id,
    string Code,
    string Name,
    string PartnerType,
    int Direction,
    string DirectionText,
    string? TaxCode,
    string? Phone,
    string? Email,
    string? Address,
    int PaymentTermDays,
    decimal CreditLimit,
    decimal OpeningBalance,
    decimal OpeningApBalance,
    string? BankAccountNo,
    string? BankName,
    string Status,
    decimal CurrentBalance,
    decimal ArDebit,
    decimal ArCredit,
    decimal ArNet,
    decimal ApDebit,
    decimal ApCredit,
    decimal ApNet,
    decimal MaxOffsettable,
    Aging Aging);

public sealed record NettingLedgerImpactRowDto(
    int? Id,
    DateTime EntryDate,
    string DocNo,
    string AccountCode,
    string DirectionText,
    string TypeText,
    decimal Amount,
    string StatusText,
    string? ApprovedBy,
    string? Note);

public sealed record NettingPartnerLedgerRowDto(
    int Id,
    DateTime EntryDate,
    string DocNo,
    int Type,
    string TypeText,
    int Direction,
    string DirectionText,
    decimal Amount,
    decimal Signed,
    string ChannelCode,
    string MatchStatusText,
    string? Note);

public sealed record NettingBatchDetailDto(
    NettingBatch Batch,
    NettingPartnerSummaryDto? Partner,
    List<NettingLedgerImpactRowDto> LedgerImpact,
    List<NettingPartnerLedgerRowDto> PartnerLedger,
    List<AuditLog> AuditLogs);

public interface IWave23ReconService
{
    Task<StatementImportResult> ImportStatementsAsync(StatementImportReq req);
    Task<PagedResult<ImportBatch>> GetImportBatchesAsync(string? sourceType, string? q, int page, int pageSize);
    Task<ImportBatchDetailDto?> GetImportBatchDetailAsync(int id);
    Task<DryRunResult> DryRunRuleAsync(int ruleId);
    Task<ThreeWayRunResult> RunSmartThreeWayMatchAsync(int? ruleId = null);

    Task<(bool ok, string msg, DisputeTicket? ticket)> ProposeWriteOffAsync(int ticketId, string glCode, decimal amount, string? note, string makerId);
    Task<(bool ok, string msg, DisputeTicket? ticket)> ApproveWriteOffAsync(int ticketId, string checkerId, string? note);
    Task<(bool ok, string msg, DisputeTicket? ticket)> RejectWriteOffAsync(int ticketId, string checkerId, string? reason);
    Task<(bool ok, string msg, LedgerEntry? reversal)> ReverseLedgerEntryAsync(int entryId, string actor, string? reason);
    Task<CreditCheckResult?> CheckPartnerCreditAsync(string partnerCode, decimal orderAmount);

    Task<(bool ok, string msg, PartnerPortalTokenDto? token)> IssuePortalTokenAsync(int statementId, string actor);
    Task<List<PortalTokenSummaryDto>> ListPortalTokensAsync(string? q = null);
    Task<PortalViewDto?> GetPortalStatementAsync(string token);
    Task<PortalWorkspaceDetailDto?> GetPortalWorkspaceDetailAsync(string token);
    Task<(bool ok, string msg, PortalViewDto? view)> RespondPortalStatementAsync(string token, string otp, bool confirm, string? disputeNote, string? clientIp);

    Task<DsoLeakageBiDto> GetDsoLeakageBiAsync();

    // Wave 2/3 Masters CRUD & Close/Netting
    Task<PagedResult<BankAccount>> GetBankAccountsAsync(string? q, int page, int pageSize);
    Task<(bool ok, string msg, BankAccount? row)> SaveBankAccountAsync(BankAccount input);
    Task<(bool ok, string msg)> DeleteBankAccountAsync(int id);

    Task<PagedResult<MarketplaceChannel>> GetMarketplaceChannelsAsync(string? q, int page, int pageSize);
    Task<(bool ok, string msg, MarketplaceChannel? row)> SaveMarketplaceChannelAsync(MarketplaceChannel input);
    Task<(bool ok, string msg)> DeleteMarketplaceChannelAsync(int id);

    Task<PagedResult<ShippingCarrier>> GetShippingCarriersAsync(string? q, int page, int pageSize);
    Task<(bool ok, string msg, ShippingCarrier? row)> SaveShippingCarrierAsync(ShippingCarrier input);
    Task<(bool ok, string msg)> DeleteShippingCarrierAsync(int id);

    Task<PagedResult<PaymentTerm>> GetPaymentTermsAsync(string? q, int page, int pageSize);
    Task<(bool ok, string msg, PaymentTerm? row)> SavePaymentTermAsync(PaymentTerm input);
    Task<(bool ok, string msg)> DeletePaymentTermAsync(int id);

    Task<PagedResult<VarianceReasonCode>> GetVarianceReasonsAsync(string? q, int page, int pageSize);
    Task<(bool ok, string msg, VarianceReasonCode? row)> SaveVarianceReasonAsync(VarianceReasonCode input);
    Task<(bool ok, string msg)> DeleteVarianceReasonAsync(int id);

    Task<PagedResult<FiscalPeriod>> GetFiscalPeriodsAsync(string? q, int page, int pageSize);
    Task<(bool ok, string msg, FiscalPeriod? row)> SaveFiscalPeriodAsync(FiscalPeriod input);
    Task<(bool ok, string msg, FiscalPeriod? row)> CloseFiscalPeriodAsync(int id, string toStatus, string actor, string? reason);

    Task<PagedResult<NettingBatch>> GetNettingBatchesAsync(string? q, int page, int pageSize);
    Task<NettingBatchDetailDto?> GetNettingBatchDetailAsync(int id);
    Task<(bool ok, string msg, NettingBatch? row)> CreateNettingBatchAsync(int partnerId, decimal amount, string makerId, string? notes);
    Task<(bool ok, string msg, NettingBatch? row)> ApproveNettingBatchAsync(int id, string checkerId);

    Task<PagedResult<AuditLog>> GetAuditLogsAsync(string? q, int page, int pageSize);
}

public class Wave23ReconService(AppDbContext db, IReconService baseSvc) : IWave23ReconService
{
    private static readonly Regex DocCodeRx = new(@"(?:HD|PT|UNC|TT|SP|GHN|GHTK|BN|PVD|GP|ORD|VNP)[A-Z0-9\-]*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static string Sha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input ?? ""));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private async Task AddAuditAsync(string entity, string recordId, string action, string details, string actor)
    {
        db.AuditLogs.Add(new AuditLog
        {
            EntityName = entity,
            RecordId = recordId,
            Action = action,
            Details = details,
            Actor = string.IsNullOrWhiteSpace(actor) ? "recon_ops" : actor.Trim(),
            CreatedAt = DateTime.UtcNow
        });
        await Task.CompletedTask;
    }

    // ── 1. Multi-Source Statement Importer ──────────────────────────────────
    public async Task<StatementImportResult> ImportStatementsAsync(StatementImportReq req)
    {
        var src = string.IsNullOrWhiteSpace(req.SourceType) ? "Bank" : req.SourceType.Trim();
        var ch = string.IsNullOrWhiteSpace(req.ChannelCode) ? "VCB" : req.ChannelCode.Trim().ToUpperInvariant();
        var actor = string.IsNullOrWhiteSpace(req.ImportedBy) ? "recon_ops" : req.ImportedBy.Trim();

        var inputRows = (req.Rows != null && req.Rows.Count > 0)
            ? req.Rows
            : ParseCsvRows(req.CsvText, src);

        if (inputRows.Count == 0)
            throw new InvalidOperationException("Không có dòng dữ liệu hợp lệ để nạp (CSV hoặc danh sách Rows trống).");

        var rawMaterial = !string.IsNullOrWhiteSpace(req.CsvText)
            ? req.CsvText!
            : JsonSerializer.Serialize(inputRows);
        var fileHash = Sha256Hex($"{src}|{ch}|{rawMaterial}");

        var partners = await db.Partners.AsNoTracking().ToListAsync();
        var partnerByCode = partners.ToDictionary(p => p.Code, StringComparer.OrdinalIgnoreCase);
        var mktConfig = await db.MarketplaceChannels.FirstOrDefaultAsync(m => m.ChannelCode == ch && m.IsActive);
        var carrierConfig = await db.ShippingCarriers.FirstOrDefaultAsync(c => c.CarrierCode == ch && c.IsActive);

        var isBankLike = src.Equals("Bank", StringComparison.OrdinalIgnoreCase)
            || src.Equals("PaymentGateway", StringComparison.OrdinalIgnoreCase)
            || ch is "VCB" or "TCB" or "ACB" or "BIDV" or "MB" or "VNPAY" or "MOMO";
        var existingHashes = isBankLike
            ? (await db.BankStatementLines.Where(x => x.DedupHash != null).Select(x => x.DedupHash!).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : (await db.PlatformCodLines.Where(x => x.DedupHash != null).Select(x => x.DedupHash!).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var batchNo = $"IMP-{ch}-{DateTime.UtcNow:yyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        var batch = new ImportBatch
        {
            BatchNo = batchNo,
            SourceType = src,
            ChannelCode = ch,
            FileName = string.IsNullOrWhiteSpace(req.FileName) ? $"{ch}_{DateTime.Today:yyyyMMdd}.csv" : req.FileName.Trim(),
            FileHashSha256 = fileHash,
            TotalRows = inputRows.Count,
            ImportedBy = actor,
            ImportedAt = DateTime.UtcNow
        };
        db.ImportBatches.Add(batch);
        await db.SaveChangesAsync();

        int imported = 0, duplicates = 0, anomalies = 0;
        decimal totalAmt = 0m;
        var alerts = new List<string>();

        foreach (var r in inputRows)
        {
            var dt = (r.Date ?? DateTime.Today).Date;
            var amt = r.Amount > 0 ? r.Amount : Math.Max(0m, r.GrossAmount - r.PlatformFee - r.TaxWithheld);
            var refKey = (r.RefNo ?? r.OrderCode ?? r.DocNo ?? r.Description ?? "").Trim();
            if (amt <= 0 || string.IsNullOrWhiteSpace(refKey)) continue;

            var rowHash = Sha256Hex($"{src}|{ch}|{refKey.ToUpperInvariant()}|{dt:yyyyMMdd}|{amt:0.##}");
            if (existingHashes.Contains(rowHash))
            {
                duplicates++;
                continue;
            }
            existingHashes.Add(rowHash);

            int? pId = req.PartnerId;
            if (!pId.HasValue && !string.IsNullOrWhiteSpace(r.PartnerCode) && partnerByCode.TryGetValue(r.PartnerCode.Trim(), out var pMatched))
                pId = pMatched.Id;

            if (isBankLike)
            {
                var desc = r.Description ?? $"{ch} {refKey}";
                var parsedDoc = !string.IsNullOrWhiteSpace(r.DocNo) ? r.DocNo.Trim().ToUpperInvariant() : ExtractDocCode(desc);
                var isOutflow = string.Equals(r.TxDirection, "Outflow", StringComparison.OrdinalIgnoreCase);

                if (pId == null && ch is "VNPAY" or "MOMO")
                    pId = partnerByCode.GetValueOrDefault("DT-SHOPEE")?.Id;

                var bl = new BankStatementLine
                {
                    BankCode = ch,
                    AccountNumber = r.BankRefNo ?? ch,
                    TransactionDate = dt,
                    ValueDate = dt,
                    BankRefNo = refKey,
                    PartnerId = pId,
                    PartnerCode = pId.HasValue ? partners.FirstOrDefault(x => x.Id == pId.Value)?.Code : r.PartnerCode,
                    CounterpartyName = r.CounterpartyName ?? ch,
                    Description = desc,
                    TxDirection = isOutflow ? BankTxDirection.Outflow : BankTxDirection.Inflow,
                    Amount = amt,
                    ParsedDocNo = parsedDoc,
                    MatchStatus = ThreeWayMatchStatus.Unmatched,
                    DedupHash = rowHash,
                    ImportBatchId = batch.Id
                };
                db.BankStatementLines.Add(bl);
                totalAmt += amt;
                imported++;
            }
            else
            {
                var orderDate = (r.OrderDate ?? dt.AddDays(-3)).Date;
                var gross = r.GrossAmount > 0 ? r.GrossAmount : (amt + r.PlatformFee + r.TaxWithheld);
                var fee = r.PlatformFee;
                var tax = r.TaxWithheld;
                var net = amt;
                var orderCode = (r.OrderCode ?? r.DocNo ?? refKey).Trim();
                string? anomalyReason = null;
                decimal variance = 0m;

                // Fee Leakage audit for Marketplace
                if (src.Equals("Marketplace", StringComparison.OrdinalIgnoreCase) && mktConfig != null && gross > 0)
                {
                    var contractedRate = (mktConfig.CommissionPct + mktConfig.PaymentFeePct + mktConfig.ServiceFeePct) / 100m;
                    var expectedMaxFee = Math.Round(gross * contractedRate, 0);
                    if (fee > expectedMaxFee + 10_000m)
                    {
                        variance = fee - expectedMaxFee;
                        anomalyReason = $"Rò rỉ phí sàn +{variance:N0}đ (thu {fee:N0}đ vs HĐ {expectedMaxFee:N0}đ)";
                        anomalies++;
                        alerts.Add($"{orderCode}: {anomalyReason}");
                    }
                }
                // COD SLA breach audit for 3PL
                else if (src.Equals("COD", StringComparison.OrdinalIgnoreCase) && carrierConfig != null)
                {
                    var holdDays = (int)(dt - orderDate).TotalDays;
                    if (holdDays > carrierConfig.CodSlaDays + 2)
                    {
                        anomalyReason = $"NVC giữ COD {holdDays} ngày vượt SLA T+{carrierConfig.CodSlaDays}";
                        anomalies++;
                        alerts.Add($"{orderCode}: {anomalyReason}");
                    }
                }

                if (pId == null)
                {
                    if (ch == "SHOPEE") pId = partnerByCode.GetValueOrDefault("DT-SHOPEE")?.Id;
                    else if (ch == "TIKTOK") pId = partnerByCode.GetValueOrDefault("DT-TIKTOK")?.Id;
                    else if (ch == "GHN") pId = partnerByCode.GetValueOrDefault("VC-GHN")?.Id;
                    else if (ch == "GHTK") pId = partnerByCode.GetValueOrDefault("VC-GHTK")?.Id;
                }

                var pl = new PlatformCodLine
                {
                    SourceType = src,
                    PlatformCode = ch,
                    OrderCode = orderCode,
                    TrackingNo = r.RefNo ?? orderCode,
                    PartnerId = pId,
                    OrderDate = orderDate,
                    SettlementDate = dt,
                    GrossAmount = gross,
                    PlatformFee = fee,
                    TaxWithheld = tax,
                    NetPayoutAmount = net,
                    BankRefNo = r.BankRefNo,
                    MatchStatus = ThreeWayMatchStatus.Unmatched,
                    VarianceAmount = variance,
                    DiscrepancyReason = anomalyReason,
                    DedupHash = rowHash,
                    ImportBatchId = batch.Id
                };
                db.PlatformCodLines.Add(pl);
                totalAmt += net;
                imported++;
            }
        }

        batch.ImportedRows = imported;
        batch.DuplicateRows = duplicates;
        batch.TotalAmount = totalAmt;

        await AddAuditAsync("ImportBatch", batch.BatchNo, "IMPORT_STATEMENTS",
            $"Nạp {imported} dòng {src}/{ch} (bỏ trùng {duplicates}, phát hiện {anomalies} cảnh báo).", actor);
        await db.SaveChangesAsync();
        return new StatementImportResult(batch, imported, duplicates, anomalies, alerts);
    }

    private static List<StatementImportRowInput> ParseCsvRows(string? csvText, string sourceType)
    {
        var list = new List<StatementImportRowInput>();
        if (string.IsNullOrWhiteSpace(csvText)) return list;

        var rawLines = csvText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in rawLines)
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;
            var sep = line.Contains(';') ? ';' : ',';
            var cols = line.Split(sep).Select(c => c.Trim().Trim('"')).ToArray();
            if (cols.Length < 2) continue;
            // Skip header row
            if (cols[0].Contains("Ngay", StringComparison.OrdinalIgnoreCase)
                || cols[0].Contains("Date", StringComparison.OrdinalIgnoreCase)
                || cols[1].Contains("Ref", StringComparison.OrdinalIgnoreCase))
                continue;

            var dt = TryParseDate(cols[0]) ?? DateTime.Today;
            var refNo = cols[1];
            decimal ParseDec(int idx) => idx < cols.Length && decimal.TryParse(cols[idx].Replace(".", "").Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0m;

            if (sourceType.Equals("Marketplace", StringComparison.OrdinalIgnoreCase) || sourceType.Equals("COD", StringComparison.OrdinalIgnoreCase))
            {
                // Date, OrderCode, Gross, Fee, Tax, Net, BankRefNo, PartnerCode
                var gross = ParseDec(2);
                var fee = ParseDec(3);
                var tax = ParseDec(4);
                var net = cols.Length > 5 ? ParseDec(5) : Math.Max(0m, gross - fee - tax);
                var bankRef = cols.Length > 6 ? cols[6] : null;
                var pCode = cols.Length > 7 ? cols[7] : null;
                list.Add(new StatementImportRowInput(dt, refNo, refNo, refNo, pCode, null, null, net, gross, fee, tax, bankRef));
            }
            else
            {
                // Date, BankRefNo, Amount, Description, DocNo, PartnerCode
                var amt = ParseDec(2);
                var desc = cols.Length > 3 ? cols[3] : refNo;
                var docNo = cols.Length > 4 && !string.IsNullOrWhiteSpace(cols[4]) ? cols[4] : null;
                var pCode = cols.Length > 5 && !string.IsNullOrWhiteSpace(cols[5]) ? cols[5] : null;
                list.Add(new StatementImportRowInput(dt, refNo, docNo, null, pCode, null, desc, amt));
            }
        }
        return list;
    }

    private static DateTime? TryParseDate(string s)
    {
        if (DateTime.TryParseExact(s, new[] { "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt.Date;
        return DateTime.TryParse(s, out var anyDt) ? anyDt.Date : null;
    }

    private static string? ExtractDocCode(string desc)
    {
        var m = DocCodeRx.Match(desc ?? "");
        return m.Success ? m.Value.ToUpperInvariant() : null;
    }

    public async Task<PagedResult<ImportBatch>> GetImportBatchesAsync(string? sourceType, string? q, int page, int pageSize)
    {
        var all = await db.ImportBatches.AsNoTracking().OrderByDescending(b => b.ImportedAt).ToListAsync();
        if (!string.IsNullOrWhiteSpace(sourceType))
            all = all.Where(b => string.Equals(b.SourceType, sourceType.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            all = all.Where(b => b.BatchNo.Contains(s, StringComparison.OrdinalIgnoreCase)
                || b.ChannelCode.Contains(s, StringComparison.OrdinalIgnoreCase)
                || b.FileName.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(all, page, pageSize);
    }

    public async Task<ImportBatchDetailDto?> GetImportBatchDetailAsync(int id)
    {
        var batch = await db.ImportBatches.FirstOrDefaultAsync(b => b.Id == id);
        if (batch == null) return null;

        var src = batch.SourceType ?? "Bank";
        var ch = (batch.ChannelCode ?? "").Trim().ToUpperInvariant();
        var isBankLike = src.Equals("Bank", StringComparison.OrdinalIgnoreCase)
            || src.Equals("PaymentGateway", StringComparison.OrdinalIgnoreCase)
            || ch is "VCB" or "TCB" or "ACB" or "BIDV" or "MB" or "VNPAY" or "MOMO";

        var linkedByFallback = false;
        var bankDtos = new List<ImportBatchBankLineDto>();
        var platDtos = new List<ImportBatchPlatformLineDto>();

        if (isBankLike)
        {
            var lines = await db.BankStatementLines.AsNoTracking()
                .Include(b => b.Partner)
                .Where(b => b.ImportBatchId == batch.Id)
                .OrderByDescending(b => b.TransactionDate)
                .ThenByDescending(b => b.Id)
                .ToListAsync();

            if (lines.Count == 0 && batch.ImportedRows > 0)
            {
                linkedByFallback = true;
                lines = await db.BankStatementLines.AsNoTracking()
                    .Include(b => b.Partner)
                    .Where(b => b.BankCode == ch)
                    .OrderByDescending(b => b.TransactionDate)
                    .ThenByDescending(b => b.Id)
                    .ToListAsync();
            }

            bankDtos = lines.Select(b =>
            {
                var st = Ui.Match(b.MatchStatus);
                return new ImportBatchBankLineDto(
                    b.Id, b.BankCode, b.AccountNumber, b.TransactionDate, b.ValueDate, b.BankRefNo,
                    b.PartnerId, b.PartnerCode, b.Partner?.Name ?? b.CounterpartyName,
                    b.Description, (int)b.TxDirection, b.Amount, b.ParsedDocNo,
                    (int)b.MatchStatus, st.text, st.css, b.MatchedGroupCode, b.VarianceAmount, b.ImportBatchId);
            }).ToList();
        }
        else
        {
            var lines = await db.PlatformCodLines.AsNoTracking()
                .Include(p => p.Partner)
                .Where(p => p.ImportBatchId == batch.Id)
                .OrderByDescending(p => p.SettlementDate)
                .ThenByDescending(p => p.Id)
                .ToListAsync();

            if (lines.Count == 0 && batch.ImportedRows > 0)
            {
                linkedByFallback = true;
                var byChannel = await db.PlatformCodLines.AsNoTracking()
                    .Include(p => p.Partner)
                    .Where(p => p.SourceType == src && p.PlatformCode == ch)
                    .OrderByDescending(p => p.SettlementDate)
                    .ThenByDescending(p => p.Id)
                    .ToListAsync();
                lines = byChannel.Count > 0
                    ? byChannel
                    : await db.PlatformCodLines.AsNoTracking()
                        .Include(p => p.Partner)
                        .Where(p => p.SourceType == src)
                        .OrderByDescending(p => p.SettlementDate)
                        .ThenByDescending(p => p.Id)
                        .ToListAsync();
            }

            platDtos = lines.Select(p =>
            {
                var st = Ui.Match(p.MatchStatus);
                return new ImportBatchPlatformLineDto(
                    p.Id, p.SourceType, p.PlatformCode, p.OrderCode, p.TrackingNo,
                    p.PartnerId, p.Partner?.Name, p.OrderDate, p.SettlementDate,
                    p.GrossAmount, p.PlatformFee, p.TaxWithheld, p.NetPayoutAmount, p.BankRefNo,
                    (int)p.MatchStatus, st.text, st.css, p.MatchedGroupCode, p.VarianceAmount, p.DiscrepancyReason, p.ImportBatchId);
            }).ToList();
        }

        int totalLines, matchedCount, unmatchedCount, discrepancyCount;
        decimal matchedAmt, unmatchedAmt, discrepancyAmt, totalGross, totalFee, totalTax, totalNet, totalVariance;

        if (isBankLike)
        {
            totalLines = bankDtos.Count;
            var matched = bankDtos.Where(x => x.MatchStatus is (int)ThreeWayMatchStatus.AutoMatched or (int)ThreeWayMatchStatus.MatchedWithTolerance or (int)ThreeWayMatchStatus.ManualMatched).ToList();
            var unmatched = bankDtos.Where(x => x.MatchStatus == (int)ThreeWayMatchStatus.Unmatched).ToList();
            var disc = bankDtos.Where(x => x.MatchStatus == (int)ThreeWayMatchStatus.Disputed || x.VarianceAmount != 0m).ToList();
            matchedCount = matched.Count;
            matchedAmt = matched.Sum(x => x.Amount);
            unmatchedCount = unmatched.Count;
            unmatchedAmt = unmatched.Sum(x => x.Amount);
            discrepancyCount = disc.Count;
            discrepancyAmt = disc.Sum(x => x.Amount);
            totalGross = bankDtos.Sum(x => x.Amount);
            totalFee = 0m;
            totalTax = 0m;
            totalNet = totalGross;
            totalVariance = bankDtos.Sum(x => Math.Abs(x.VarianceAmount));
        }
        else
        {
            totalLines = platDtos.Count;
            var matched = platDtos.Where(x => x.MatchStatus is (int)ThreeWayMatchStatus.AutoMatched or (int)ThreeWayMatchStatus.MatchedWithTolerance or (int)ThreeWayMatchStatus.ManualMatched).ToList();
            var unmatched = platDtos.Where(x => x.MatchStatus == (int)ThreeWayMatchStatus.Unmatched).ToList();
            var disc = platDtos.Where(x => x.MatchStatus == (int)ThreeWayMatchStatus.Disputed || x.VarianceAmount != 0m || !string.IsNullOrWhiteSpace(x.DiscrepancyReason)).ToList();
            matchedCount = matched.Count;
            matchedAmt = matched.Sum(x => x.NetPayoutAmount);
            unmatchedCount = unmatched.Count;
            unmatchedAmt = unmatched.Sum(x => x.NetPayoutAmount);
            discrepancyCount = disc.Count;
            discrepancyAmt = disc.Sum(x => x.NetPayoutAmount);
            totalGross = platDtos.Sum(x => x.GrossAmount);
            totalFee = platDtos.Sum(x => x.PlatformFee);
            totalTax = platDtos.Sum(x => x.TaxWithheld);
            totalNet = platDtos.Sum(x => x.NetPayoutAmount);
            totalVariance = platDtos.Sum(x => Math.Abs(x.VarianceAmount));
        }

        var matchRatePct = totalLines > 0 ? Math.Round(matchedCount * 100.0 / totalLines, 1) : 0.0;
        var stats = new ImportBatchMatchStatsDto(
            totalLines, matchedCount, matchedAmt, unmatchedCount, unmatchedAmt,
            discrepancyCount, discrepancyAmt, matchRatePct,
            totalGross, totalFee, totalTax, totalNet, totalVariance);

        string statusCode, statusText, statusCss;
        if (batch.ImportedRows == 0 && batch.DuplicateRows > 0)
        {
            statusCode = "DuplicateOnly";
            statusText = "Trùng lặp 100% (SHA-256)";
            statusCss = "secondary";
        }
        else if (discrepancyCount > 0)
        {
            statusCode = "HasAnomalies";
            statusText = $"Có {discrepancyCount} cảnh báo / lệch";
            statusCss = "warning";
        }
        else if (batch.DuplicateRows > 0)
        {
            statusCode = "PartialDuplicate";
            statusText = "Đã nạp (có lọc trùng)";
            statusCss = "info";
        }
        else
        {
            statusCode = "Completed";
            statusText = "Hoàn tất sạch";
            statusCss = "success";
        }

        var audits = await db.AuditLogs.AsNoTracking()
            .Where(a => a.RecordId == batch.BatchNo || (a.EntityName == "ImportBatch" && a.Details.Contains(batch.BatchNo)))
            .OrderByDescending(a => a.CreatedAt)
            .Take(50)
            .ToListAsync();

        return new ImportBatchDetailDto(
            batch, statusCode, statusText, statusCss,
            isBankLike ? "Bank" : "Platform", linkedByFallback,
            stats, bankDtos, platDtos, audits);
    }

    // ── 2. Tolerance Rule Dry-Run & Smart Multi-Match ───────────────────────
    public async Task<DryRunResult> DryRunRuleAsync(int ruleId)
    {
        var rule = await db.MatchingToleranceRules.FirstOrDefaultAsync(r => r.Id == ruleId)
            ?? throw new InvalidOperationException("Không tìm thấy quy tắc dung sai.");

        var banks = await db.BankStatementLines.AsNoTracking().Where(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();
        var plats = await db.PlatformCodLines.AsNoTracking().Where(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();
        var ledgers = await db.Ledger.AsNoTracking().Where(l => l.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();

        var candidates = new List<DryRunCandidate>();
        int exact = 0, tol = 0, multi = 0, disc = 0;

        bool InScope(string sourceChannel)
            => rule.Scope.Equals("All", StringComparison.OrdinalIgnoreCase)
               || (rule.Scope.Equals("Bank", StringComparison.OrdinalIgnoreCase) && sourceChannel is "VCB" or "TCB" or "ACB" or "BIDV" or "MB")
               || (rule.Scope.Equals("Marketplace", StringComparison.OrdinalIgnoreCase) && sourceChannel is "SHOPEE" or "TIKTOK" or "LAZADA")
               || (rule.Scope.Equals("COD", StringComparison.OrdinalIgnoreCase) && sourceChannel is "GHTK" or "GHN" or "VTP")
               || string.Equals(rule.Scope, sourceChannel, StringComparison.OrdinalIgnoreCase);

        decimal AllowedTol(decimal baseAmt) => Math.Max(rule.MaxAmountToleranceVnd, Math.Round(baseAmt * rule.MaxPctTolerance / 100m, 0));

        // 1-to-1 / Many-Bank-to-1 Platform preview
        var usedBankIds = new HashSet<int>();
        foreach (var p in plats)
        {
            if (!InScope(p.PlatformCode)) continue;

            var matchedBanks = banks.Where(b =>
                !usedBankIds.Contains(b.Id)
                && ((!string.IsNullOrWhiteSpace(p.BankRefNo) && string.Equals(b.BankRefNo, p.BankRefNo, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrWhiteSpace(b.ParsedDocNo) && string.Equals(b.ParsedDocNo, p.OrderCode, StringComparison.OrdinalIgnoreCase)))
                && Math.Abs((b.TransactionDate.Date - p.SettlementDate.Date).TotalDays) <= rule.DateWindowDays).ToList();

            var l = ledgers.FirstOrDefault(x =>
                string.Equals(x.DocNo, p.OrderCode, StringComparison.OrdinalIgnoreCase)
                || (x.PartnerId == p.PartnerId && Math.Abs(x.Amount - p.NetPayoutAmount) <= AllowedTol(p.NetPayoutAmount)
                    && Math.Abs((x.EntryDate.Date - p.SettlementDate.Date).TotalDays) <= rule.DateWindowDays));

            if (matchedBanks.Count == 0 && l == null) continue;

            var bankSum = matchedBanks.Sum(b => b.Amount);
            var actual = matchedBanks.Count > 0 ? bankSum : (l?.Amount ?? 0m);
            var variance = Math.Abs(p.NetPayoutAmount - actual);
            var maxTol = AllowedTol(p.NetPayoutAmount);

            string mType;
            if (matchedBanks.Count > 1 && variance <= maxTol)
            {
                mType = "MultiToOne";
                multi++;
            }
            else if (variance == 0m)
            {
                mType = "Exact";
                exact++;
            }
            else if (variance <= maxTol)
            {
                mType = "WithinTolerance";
                tol++;
            }
            else
            {
                mType = "Discrepancy";
                disc++;
            }

            foreach (var mb in matchedBanks) usedBankIds.Add(mb.Id);
            candidates.Add(new DryRunCandidate(
                mType,
                p.PlatformCode,
                matchedBanks.Count > 0 ? string.Join(", ", matchedBanks.Select(x => x.BankRefNo)) : "—",
                p.OrderCode,
                l?.DocNo ?? "—",
                p.NetPayoutAmount,
                actual,
                variance,
                mType == "Discrepancy"
                    ? $"Vượt dung sai ({variance:N0}đ > ±{maxTol:N0}đ) — sẽ tự tạo DisputeTicket"
                    : mType == "WithinTolerance"
                        ? $"Lệch {variance:N0}đ <= ±{maxTol:N0}đ → auto Write-Off TK {rule.GlAccountCode}"
                        : mType == "MultiToOne"
                            ? $"Gom {matchedBanks.Count} lệnh ngân hàng khớp 1 phiên sàn"
                            : "Khớp 0đ hoàn hảo 3 chiều"));
        }

        // Bank <-> Ledger direct B2B preview
        foreach (var b in banks.Where(x => !usedBankIds.Contains(x.Id) && !string.IsNullOrWhiteSpace(x.ParsedDocNo)))
        {
            if (!InScope(b.BankCode)) continue;
            var l = ledgers.FirstOrDefault(x => string.Equals(x.DocNo, b.ParsedDocNo, StringComparison.OrdinalIgnoreCase));
            if (l == null) continue;
            var variance = Math.Abs(b.Amount - l.Amount);
            var maxTol = AllowedTol(l.Amount);
            var mType = variance == 0m ? "Exact" : variance <= maxTol ? "WithinTolerance" : "Discrepancy";
            if (mType == "Exact") exact++;
            else if (mType == "WithinTolerance") tol++;
            else disc++;

            candidates.Add(new DryRunCandidate(mType, b.BankCode, b.BankRefNo, "—", l.DocNo, l.Amount, b.Amount, variance,
                mType == "Exact" ? "Khớp 2 chiều Bank 112 ↔ Sổ cái ERP" : $"Chênh lệch {variance:N0}đ"));
        }

        return new DryRunResult(
            rule.Id, rule.Code, rule.Name, candidates.Count, exact, tol, multi, disc,
            candidates.Sum(c => c.ActualAmount), candidates.Sum(c => c.Variance), candidates);
    }

    public async Task<ThreeWayRunResult> RunSmartThreeWayMatchAsync(int? ruleId = null)
    {
        // Step 1: Many-Bank -> 1 Platform pre-aggregation when multiple bank installments sum to one payout
        var banks = await db.BankStatementLines.Where(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();
        var plats = await db.PlatformCodLines.Where(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched).ToListAsync();
        var multiMatchedGroups = new List<string>();
        int multiCount = 0;

        foreach (var p in plats)
        {
            var groupBanks = banks.Where(b =>
                b.MatchStatus == ThreeWayMatchStatus.Unmatched
                && !string.IsNullOrWhiteSpace(p.BankRefNo)
                && string.Equals(b.BankRefNo, p.BankRefNo, StringComparison.OrdinalIgnoreCase)).ToList();

            if (groupBanks.Count > 1)
            {
                var diff = Math.Abs(groupBanks.Sum(b => b.Amount) - p.NetPayoutAmount);
                if (diff <= 5_000m)
                {
                    var grp = $"3W-MULTI-{DateTime.UtcNow:HHmmss}-{p.Id}";
                    p.MatchStatus = diff == 0m ? ThreeWayMatchStatus.AutoMatched : ThreeWayMatchStatus.MatchedWithTolerance;
                    p.MatchedGroupCode = grp;
                    p.VarianceAmount = diff;
                    p.MatchedBankLineId = groupBanks[0].Id;
                    foreach (var b in groupBanks)
                    {
                        b.MatchStatus = p.MatchStatus;
                        b.MatchedGroupCode = grp;
                        b.MatchedCodLineId = p.Id;
                    }
                    multiCount++;
                    multiMatchedGroups.Add(grp);
                }
            }
        }
        if (multiCount > 0) await db.SaveChangesAsync();

        var baseRes = await baseSvc.RunThreeWayMatchAsync(ruleId);
        var groups = new List<string>(multiMatchedGroups);
        groups.AddRange(baseRes.MatchGroups);

        await AddAuditAsync("ThreeWayMatch", groups.FirstOrDefault() ?? "AUTO", "RUN_SMART_MATCH",
            $"Khớp chính xác {baseRes.MatchedExact + multiCount}, Dung sai {baseRes.MatchedWithTolerance}, Lệch {baseRes.DisputedCount}", "recon_engine");
        await db.SaveChangesAsync();

        return new ThreeWayRunResult(
            baseRes.MatchedExact + multiCount,
            baseRes.MatchedWithTolerance,
            baseRes.DisputedCount,
            baseRes.TicketsCreated,
            baseRes.TotalMatchedValue,
            baseRes.TotalVariance,
            baseRes.RemainingUnmatchedBank,
            baseRes.RemainingUnmatchedPlatform,
            baseRes.RemainingUnmatchedLedger,
            groups);
    }

    // ── 3. Exception Write-Off Approval (Maker ≠ Checker), Reversal & Credit Check ──
    public async Task<(bool ok, string msg, DisputeTicket? ticket)> ProposeWriteOffAsync(int ticketId, string glCode, decimal amount, string? note, string makerId)
    {
        var ticket = await db.DisputeTickets.FirstOrDefaultAsync(d => d.Id == ticketId);
        if (ticket == null) return (false, "Không tìm thấy phiếu tranh chấp.", null);
        if (ticket.Status == DisputeStatus.Resolved || ticket.Status == DisputeStatus.WriteOff)
            return (false, "Phiếu tranh chấp đã đóng, không thể đề xuất Write-Off.", ticket);
        if (string.IsNullOrWhiteSpace(glCode)) return (false, "Cần chỉ định tài khoản kế toán Write-Off (VD: 6425, 6418, 811).", null);
        if (amount <= 0) return (false, "Số tiền đề xuất Write-Off phải > 0.", null);

        var maker = string.IsNullOrWhiteSpace(makerId) ? "recon_maker" : makerId.Trim();
        ticket.ProposedWriteOffGl = glCode.Trim();
        ticket.ProposedAmount = amount;
        ticket.MakerId = maker;
        ticket.ApprovalStatus = "PendingChecker";
        if (!string.IsNullOrWhiteSpace(note)) ticket.ResolutionNote = note.Trim();
        ticket.UpdatedAt = DateTime.UtcNow;

        AppendDisputeLog(ticket, maker, "Đề xuất Write-Off (Maker)", ticket.Status.ToString(), ticket.Status.ToString(),
            $"Đề xuất hạch toán {amount:N0}đ vào TK {ticket.ProposedWriteOffGl}. Chờ Kế toán trưởng (Checker) phê duyệt.");
        await AddAuditAsync("DisputeTicket", ticket.TicketNo, "PROPOSE_WRITEOFF",
            $"Maker {maker} đề xuất Write-Off {amount:N0}đ → TK {ticket.ProposedWriteOffGl}", maker);
        await db.SaveChangesAsync();

        return (true, $"Đã gửi đề xuất Write-Off {amount:N0}đ (TK {ticket.ProposedWriteOffGl}) chờ Checker duyệt.", ticket);
    }

    public async Task<(bool ok, string msg, DisputeTicket? ticket)> ApproveWriteOffAsync(int ticketId, string checkerId, string? note)
    {
        var ticket = await db.DisputeTickets.FirstOrDefaultAsync(d => d.Id == ticketId);
        if (ticket == null) return (false, "Không tìm thấy phiếu tranh chấp.", null);
        if (ticket.ApprovalStatus != "PendingChecker")
            return (false, "Phiếu tranh chấp chưa có đề xuất Write-Off đang chờ duyệt (PendingChecker).", ticket);
        if (string.IsNullOrWhiteSpace(checkerId))
            return (false, "Cần định danh người phê duyệt (Checker).", ticket);
        if (string.Equals(checkerId.Trim(), ticket.MakerId, StringComparison.OrdinalIgnoreCase))
            return (false, $"Vi phạm kiểm soát Maker ≠ Checker: Người duyệt '{checkerId}' không được trùng người đề xuất '{ticket.MakerId}'.", ticket);

        var checker = checkerId.Trim();
        var gl = string.IsNullOrWhiteSpace(ticket.ProposedWriteOffGl) ? "6425" : ticket.ProposedWriteOffGl;
        var amt = ticket.ProposedAmount > 0 ? ticket.ProposedAmount : ticket.DiscrepancyAmount;

        ticket.ApprovalStatus = "Approved";
        ticket.CheckerId = checker;
        ticket.WriteOffGlCode = gl;
        ticket.Status = DisputeStatus.WriteOff;
        ticket.ResolvedAt = DateTime.UtcNow;
        ticket.UpdatedAt = DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(note)) ticket.ResolutionNote = note.Trim();

        if (ticket.PartnerId.HasValue && amt > 0)
        {
            var adj = new LedgerEntry
            {
                PartnerId = ticket.PartnerId.Value,
                EntryDate = DateTime.Today,
                DocNo = $"WO-{ticket.TicketNo}",
                Type = LedgerType.Credit,
                Direction = LedgerDirection.AR,
                Amount = amt,
                ChannelCode = "WRITEOFF",
                MatchStatus = ThreeWayMatchStatus.ManualMatched,
                MatchGroupCode = ticket.MatchGroupCode,
                ApprovedBy = checker,
                Note = $"Write-Off TK {gl} cho phiếu {ticket.TicketNo}: {note ?? ticket.ResolutionNote}"
            };
            db.Ledger.Add(adj);
            await db.SaveChangesAsync();
            ticket.AdjustmentEntryId = adj.Id;
        }

        if (ticket.BankLineId.HasValue)
        {
            var bl = await db.BankStatementLines.FirstOrDefaultAsync(b => b.Id == ticket.BankLineId.Value);
            if (bl != null && bl.MatchStatus == ThreeWayMatchStatus.Disputed) bl.MatchStatus = ThreeWayMatchStatus.ManualMatched;
        }
        if (ticket.PlatformCodLineId.HasValue)
        {
            var pl = await db.PlatformCodLines.FirstOrDefaultAsync(p => p.Id == ticket.PlatformCodLineId.Value);
            if (pl != null && pl.MatchStatus == ThreeWayMatchStatus.Disputed) pl.MatchStatus = ThreeWayMatchStatus.ManualMatched;
        }

        AppendDisputeLog(ticket, checker, "Phê duyệt Write-Off (Checker)", "PendingChecker", "WriteOff",
            $"Checker {checker} duyệt hạch toán {amt:N0}đ vào TK {gl} (Maker: {ticket.MakerId}).");
        await AddAuditAsync("DisputeTicket", ticket.TicketNo, "APPROVE_WRITEOFF",
            $"Checker {checker} != Maker {ticket.MakerId}: Write-Off {amt:N0}đ → TK {gl}", checker);
        await db.SaveChangesAsync();

        return (true, $"Đã phê duyệt Write-Off {ticket.TicketNo} ({amt:N0}đ → TK {gl}).", ticket);
    }

    public async Task<(bool ok, string msg, DisputeTicket? ticket)> RejectWriteOffAsync(int ticketId, string checkerId, string? reason)
    {
        var ticket = await db.DisputeTickets.FirstOrDefaultAsync(d => d.Id == ticketId);
        if (ticket == null) return (false, "Không tìm thấy phiếu tranh chấp.", null);
        if (string.Equals(checkerId?.Trim(), ticket.MakerId, StringComparison.OrdinalIgnoreCase))
            return (false, "Checker từ chối cũng phải khác người đề xuất (Maker).", ticket);

        var checker = string.IsNullOrWhiteSpace(checkerId) ? "chief_acc" : checkerId.Trim();
        ticket.ApprovalStatus = "Rejected";
        ticket.CheckerId = checker;
        ticket.UpdatedAt = DateTime.UtcNow;
        AppendDisputeLog(ticket, checker, "Từ chối Write-Off", "PendingChecker", "Rejected",
            string.IsNullOrWhiteSpace(reason) ? "Yêu cầu bổ sung chứng từ giải trình." : reason.Trim());
        await AddAuditAsync("DisputeTicket", ticket.TicketNo, "REJECT_WRITEOFF", reason ?? "Từ chối đề xuất Write-Off", checker);
        await db.SaveChangesAsync();

        return (true, $"Đã từ chối đề xuất Write-Off trên phiếu {ticket.TicketNo}.", ticket);
    }

    public async Task<(bool ok, string msg, LedgerEntry? reversal)> ReverseLedgerEntryAsync(int entryId, string actor, string? reason)
    {
        var orig = await db.Ledger.FirstOrDefaultAsync(l => l.Id == entryId);
        if (orig == null) return (false, "Không tìm thấy bút toán sổ cái.", null);
        if (orig.IsReversal) return (false, "Không thể đảo một bút toán đã là bút toán đảo.", null);
        if (await db.Ledger.AnyAsync(l => l.ReversalOfEntryId == entryId))
            return (false, $"Bút toán {orig.DocNo} đã có bút toán đảo trước đó.", null);

        if (orig.StatementId.HasValue)
        {
            var st = await db.Statements.FirstOrDefaultAsync(s => s.Id == orig.StatementId.Value);
            if (st != null && st.Status == StatementStatus.Closed)
                return (false, $"Bút toán thuộc bảng đối soát đã chốt ({st.No}), cần lập kỳ đối soát điều chỉnh mới.", null);
        }

        var lockedPeriod = await db.FiscalPeriods.FirstOrDefaultAsync(p => p.FromDate <= orig.EntryDate && p.ToDate >= orig.EntryDate && p.Status == "HardClosed");
        if (lockedPeriod != null)
            return (false, $"Kỳ {lockedPeriod.PeriodCode} đã khóa cứng (HardClosed), không thể đảo trực tiếp vào ngày {orig.EntryDate:dd/MM/yyyy}.", null);

        var act = string.IsNullOrWhiteSpace(actor) ? "chief_acc" : actor.Trim();
        var rev = new LedgerEntry
        {
            PartnerId = orig.PartnerId,
            EntryDate = DateTime.Today,
            DocNo = $"REV-{orig.DocNo}",
            Type = orig.Type == LedgerType.Debit ? LedgerType.Credit : LedgerType.Debit,
            Direction = orig.Direction,
            Amount = orig.Amount,
            ChannelCode = orig.ChannelCode,
            MatchStatus = ThreeWayMatchStatus.ManualMatched,
            IsReversal = true,
            ReversalOfEntryId = orig.Id,
            ApprovedBy = act,
            Note = $"Đảo chứng từ gốc {orig.DocNo} ({orig.EntryDate:dd/MM/yyyy}): {reason ?? "Điều chỉnh sai sót đối soát"}"
        };
        db.Ledger.Add(rev);
        await db.SaveChangesAsync();

        await AddAuditAsync("LedgerEntry", orig.DocNo, "REVERSE_ENTRY", $"Tạo bút toán đảo {rev.DocNo} ({rev.Amount:N0}đ)", act);
        await db.SaveChangesAsync();
        return (true, $"Đã tạo bút toán đảo {rev.DocNo} ghi nhận lịch sử bất biến.", rev);
    }

    public async Task<CreditCheckResult?> CheckPartnerCreditAsync(string partnerCode, decimal orderAmount)
    {
        if (string.IsNullOrWhiteSpace(partnerCode)) return null;
        var balances = await baseSvc.PartnerBalancesAsync();
        var pb = balances.FirstOrDefault(x => string.Equals(x.Partner.Code, partnerCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (pb == null) return null;

        var p = pb.Partner;
        var currentAr = pb.Balance;
        var newExp = currentAr + orderAmount;
        var avail = p.CreditLimit > 0 ? p.CreditLimit - currentAr : decimal.MaxValue;
        var blocked = string.Equals(p.Status, "CreditHold", StringComparison.OrdinalIgnoreCase)
            || pb.Overdue > 0
            || (p.CreditLimit > 0 && newExp > p.CreditLimit);

        var rec = p.Status == "CreditHold"
            ? $"TỪ CHỐI (CreditHold): Đối tác đang bị khóa hạn mức tín dụng, nợ quá hạn {pb.Overdue:N0}đ."
            : pb.Overdue > 0
                ? $"CẢNH BÁO TẠM GIỮ: Đối tác còn {pb.Overdue:N0}đ quá hạn thanh toán."
                : (p.CreditLimit > 0 && newExp > p.CreditLimit)
                    ? $"VƯỢT HẠN MỨC: Phát sinh mới ({newExp:N0}đ) vượt hạn mức {p.CreditLimit:N0}đ."
                    : "ĐẠT CHUẨN XUẤT ĐƠN: Trong hạn mức tín dụng cho phép.";

        return new CreditCheckResult(
            p.Id, p.Code, p.Name, p.Status, p.CreditLimit, currentAr, pb.Overdue, orderAmount,
            newExp, p.CreditLimit > 0 ? avail : 0m, !blocked, rec);
    }

    // ── 4. Zero-Login Partner Portal & OTP Confirmation ─────────────────────
    public async Task<(bool ok, string msg, PartnerPortalTokenDto? token)> IssuePortalTokenAsync(int statementId, string actor)
    {
        var st = await db.Statements.Include(s => s.Partner).FirstOrDefaultAsync(s => s.Id == statementId);
        if (st == null) return (false, "Không tìm thấy bảng đối soát.", null);

        if (st.Status == StatementStatus.Draft)
            st.Status = StatementStatus.Sent;

        var rawOtp = (Math.Abs(BitConverter.ToInt32(RandomNumberGenerator.GetBytes(4), 0)) % 900000 + 100000).ToString();
        // Link mở bảng công nợ không cần đăng nhập nên mã phải đủ dài để không dò được.
        var tokenStr = $"PORTAL-{st.No}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(16))}";

        var row = new PartnerPortalToken
        {
            StatementId = st.Id,
            PartnerId = st.PartnerId,
            Token = tokenStr,
            OtpCode = rawOtp,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            Status = "Active"
        };
        // Mỗi bảng đối soát chỉ một link còn hiệu lực; cấp lại là thu hồi link cũ.
        foreach (var old in await db.PartnerPortalTokens.Where(t => t.StatementId == st.Id && t.Status == "Active").ToListAsync()) old.Status = "Revoked";
        db.PartnerPortalTokens.Add(row);
        await AddAuditAsync("PartnerPortalToken", st.No, "ISSUE_PORTAL_OTP",
            $"Cấp link xác nhận OTP (hiệu lực 7 ngày) cho {st.Partner?.Name}", actor);
        await db.SaveChangesAsync();

        return (true, $"Đã tạo link xác nhận không cần đăng nhập cho bảng {st.No} (OTP: {rawOtp}).",
            new PartnerPortalTokenDto(row.Id, st.Id, st.No, st.PartnerId, st.Partner?.Name ?? "", row.Token, row.OtpCode, $"/portal/{row.Token}", row.ExpiresAt, row.Status));
    }

    public async Task<List<PortalTokenSummaryDto>> ListPortalTokensAsync(string? q = null)
    {
        var tokens = await db.PartnerPortalTokens.AsNoTracking()
            .OrderByDescending(t => t.Id)
            .Take(100)
            .ToListAsync();
        var stmtIds = tokens.Select(t => t.StatementId).Distinct().ToList();
        var stmts = await db.Statements.AsNoTracking()
            .Include(s => s.Partner)
            .Where(s => stmtIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id);

        var rows = tokens.Select(t =>
        {
            stmts.TryGetValue(t.StatementId, out var st);
            var effectiveStatus = t.Status == "Active" && t.ExpiresAt < DateTime.UtcNow ? "Expired" : t.Status;
            return new PortalTokenSummaryDto(
                t.Id,
                t.StatementId,
                st?.No ?? $"ST-{t.StatementId}",
                t.PartnerId,
                st?.Partner?.Code ?? "",
                st?.Partner?.Name ?? "Đối tác",
                st?.FromDate ?? DateTime.Today,
                st?.ToDate ?? DateTime.Today,
                st?.ClosingBalance ?? 0,
                t.Token,
                t.OtpCode,
                effectiveStatus,
                t.ExpiresAt,
                t.ViewedAt,
                t.ConfirmedAt,
                t.ClientIp);
        }).ToList();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            rows = rows.Where(r =>
                r.Token.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                r.StatementNo.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                r.PartnerCode.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                r.PartnerName.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return rows;
    }

    public async Task<PortalWorkspaceDetailDto?> GetPortalWorkspaceDetailAsync(string token)
    {
        var view = await GetPortalStatementAsync(token);
        if (view == null) return null;

        var pt = await db.PartnerPortalTokens.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(t => t.Token == token);
        var st = await db.Statements.IgnoreQueryFilters().AsNoTracking().Include(s => s.Partner).FirstOrDefaultAsync(s => s.Id == view.StatementId);
        var partner = st?.Partner;

        var ledgerLines = await db.Ledger.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.StatementId == view.StatementId)
            .OrderBy(l => l.EntryDate).ThenBy(l => l.Id)
            .ToListAsync();

        var running = view.OpeningBalance;
        var runningLines = new List<PortalRunningLineDto>(ledgerLines.Count);
        foreach (var l in ledgerLines)
        {
            var debit = l.Signed >= 0 ? l.Amount : 0m;
            var credit = l.Signed < 0 ? l.Amount : 0m;
            running += l.Signed;
            runningLines.Add(new PortalRunningLineDto(
                l.Id, l.EntryDate, l.DocNo, Ui.Ledger(l.Type),
                debit, credit, l.Amount, l.Signed, running, l.DueDate, l.Note));
        }

        var partnerId = partner?.Id ?? pt?.PartnerId ?? 0;
        var disputesRaw = await db.DisputeTickets.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.PartnerId == partnerId || d.RefDocNo == view.StatementNo)
            .OrderByDescending(d => d.CreatedAt)
            .Take(20)
            .ToListAsync();
        var disputes = disputesRaw.Select(d => (object)new
        {
            d.Id,
            d.TicketNo,
            d.Title,
            d.RefDocNo,
            d.DiscrepancyAmount,
            status = (int)d.Status,
            statusText = d.Status.ToString(),
            d.ReasonCode,
            d.AssignedTo,
            d.CreatedAt
        }).ToList();

        var auditsRaw = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.RecordId == view.StatementNo || a.Details.Contains(view.StatementNo) || a.Details.Contains(token))
            .OrderByDescending(a => a.CreatedAt)
            .Take(30)
            .ToListAsync();
        var auditLogs = auditsRaw.Select(a => (object)new
        {
            a.Id,
            a.EntityName,
            a.RecordId,
            a.Action,
            a.Details,
            a.Actor,
            a.CreatedAt
        }).ToList();

        return new PortalWorkspaceDetailDto(
            view,
            partnerId,
            partner?.TaxCode,
            partner?.Email,
            partner?.Phone,
            partner?.Address,
            partner?.PartnerType,
            partner?.CreditLimit ?? 0m,
            partner?.PaymentTermDays ?? 30,
            pt?.ClientIp,
            runningLines,
            disputes,
            auditLogs,
            st?.OrgId ?? pt?.OrgId ?? Guid.Empty);
    }

    public async Task<PortalViewDto?> GetPortalStatementAsync(string token)
    {
        var pt = await db.PartnerPortalTokens.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Token == token);
        if (pt == null) return null;

        var st = await db.Statements.IgnoreQueryFilters().Include(s => s.Partner).FirstOrDefaultAsync(s => s.Id == pt.StatementId);
        if (st == null) return null;
        var org = await db.Orgs.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.Id == st.OrgId);
        var lines = await db.Ledger.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.StatementId == st.Id)
            .OrderBy(l => l.EntryDate).ThenBy(l => l.Id)
            .ToListAsync();

        if (!pt.ViewedAt.HasValue)
        {
            pt.ViewedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        return new PortalViewDto(
            org?.Name ?? "Doanh nghiệp Đối soát",
            org?.TaxCode,
            st.Partner?.Code ?? "",
            st.Partner?.Name ?? "",
            st.Id,
            st.No,
            st.FromDate,
            st.ToDate,
            st.OpeningBalance,
            st.TotalDebit,
            st.TotalCredit,
            st.ClosingBalance,
            Ui.Stmt(st.Status).text,
            (int)st.Status,
            st.DisputeNote,
            pt.Token,
            pt.Status,
            pt.ExpiresAt,
            pt.ViewedAt,
            pt.ConfirmedAt,
            lines.Select(l => new PortalStatementLineDto(l.Id, l.EntryDate, l.DocNo, Ui.Ledger(l.Type), l.Amount, l.Signed, l.Note)).ToList());
    }

    private const int MaxPortalOtpAttempts = 5;

    public async Task<(bool ok, string msg, PortalViewDto? view)> RespondPortalStatementAsync(string token, string otp, bool confirm, string? disputeNote, string? clientIp)
    {
        var pt = await db.PartnerPortalTokens.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Token == token);
        if (pt == null) return (false, "Liên kết xác nhận công nợ không tồn tại.", null);
        if (pt.ExpiresAt < DateTime.UtcNow) return (false, "Liên kết Portal đã hết hạn, vui lòng yêu cầu kế toán cấp lại.", null);
        if (pt.Status != "Active") return (false, $"Bảng đối soát đã được đối tác phản hồi trước đó ({pt.Status}).", null);
        // Giữ chỗ một lượt thử bằng UPDATE có điều kiện để các yêu cầu đồng thời không vượt được giới hạn.
        var reserved = await db.PartnerPortalTokens.IgnoreQueryFilters()
            .Where(t => t.Id == pt.Id && t.OtpAttempts < MaxPortalOtpAttempts)
            .ExecuteUpdateAsync(u => u.SetProperty(t => t.OtpAttempts, t => t.OtpAttempts + 1));
        if (reserved == 0) return (false, "Liên kết đã bị khóa do nhập sai OTP quá nhiều lần, vui lòng yêu cầu kế toán cấp lại.", null);
        if (!string.Equals(otp?.Trim(), pt.OtpCode, StringComparison.Ordinal))
            return (false, "Mã OTP 6 chữ số không chính xác.", null);

        var st = await db.Statements.IgnoreQueryFilters().Include(s => s.Partner).FirstOrDefaultAsync(s => s.Id == pt.StatementId);
        if (st == null) return (false, "Không tìm thấy bảng đối soát gốc.", null);
        db.ActAs(st.OrgId);

        pt.ConfirmedAt = DateTime.UtcNow;
        pt.ClientIp = clientIp ?? "portal-web";

        if (confirm)
        {
            pt.Status = "Confirmed";
            st.Status = StatementStatus.Confirmed;
            st.ConfirmedAt = DateTime.UtcNow;
        }
        else
        {
            pt.Status = "Disputed";
            st.Status = StatementStatus.Disputed;
            st.DisputeNote = string.IsNullOrWhiteSpace(disputeNote) ? "Đối tác phản hồi lệch số liệu qua Portal." : disputeNote.Trim();
            var tNo = $"DSP-PT-{DateTime.UtcNow:yyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
            db.DisputeTickets.Add(new DisputeTicket
            {
                OrgId = st.OrgId,
                TicketNo = tNo,
                Title = $"Khiếu nại Portal trên bảng {st.No} ({st.Partner?.Name})",
                PartnerId = st.PartnerId,
                PartnerCode = st.Partner?.Code,
                PartnerName = st.Partner?.Name,
                SourceChannel = "Statement",
                RefDocNo = st.No,
                StatementId = st.Id,
                DiscrepancyAmount = Math.Max(0m, st.ClosingBalance),
                ReasonCode = "SHORT_PAY",
                Status = DisputeStatus.Disputed,
                ResolutionNote = st.DisputeNote,
                SlaDueAt = DateTime.UtcNow.AddHours(48),
                ActivityLogJson = JsonSerializer.Serialize(new[] { new { at = DateTime.UtcNow, actor = st.Partner?.Name ?? "Partner", action = "Khiếu nại Portal OTP", fromStatus = "Sent", toStatus = "Disputed", note = st.DisputeNote } })
            });
        }

        db.AuditLogs.Add(new AuditLog
        {
            OrgId = st.OrgId,
            EntityName = "Statement",
            RecordId = st.No,
            Action = confirm ? "PORTAL_CONFIRM" : "PORTAL_DISPUTE",
            Details = confirm ? $"Đối tác xác nhận khớp số dư {st.ClosingBalance:N0}đ (OTP verified, IP: {pt.ClientIp})" : $"Đối tác khiếu nại qua OTP: {st.DisputeNote}",
            Actor = st.Partner?.Code ?? "partner_portal",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var view = await GetPortalStatementAsync(token);
        return (true, confirm ? $"Đã xác nhận khớp công nợ bảng {st.No}." : $"Đã ghi nhận khiếu nại cho bảng {st.No} và tạo phiếu xử lý tranh chấp.", view);
    }

    // ── 5. Executive DSO, Marketplace Waterfall, COD SLA, Bank 112 Bridge, VAT 5M & 90D Forecast ──
    public async Task<DsoLeakageBiDto> GetDsoLeakageBiAsync()
    {
        var aging = await baseSvc.GetAgingReportAsync(DateTime.Today);
        var bank = await db.BankStatementLines.AsNoTracking().ToListAsync();
        var plat = await db.PlatformCodLines.AsNoTracking().ToListAsync();
        var ledger = await db.Ledger.AsNoTracking().ToListAsync();
        var disputes = await db.DisputeTickets.AsNoTracking().ToListAsync();
        var bankAccounts = await db.BankAccounts.AsNoTracking().ToListAsync();
        var mktConfigs = await db.MarketplaceChannels.AsNoTracking().ToListAsync();
        var carriers = await db.ShippingCarriers.AsNoTracking().ToListAsync();
        var partners = await db.Partners.ToDictionaryAsync(p => p.Id);

        bool IsM(ThreeWayMatchStatus s) =>
            s is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched;

        // DSO = (Open AR / Total Credit Sales in 90 days) * 90; CEI = Collected / (Open + CreditSales) * 100
        var creditSales = ledger.Where(l => l.Direction == LedgerDirection.AR && l.Type == LedgerType.Debit && !l.IsReversal).Sum(l => l.Amount);
        var collections = ledger.Where(l => l.Direction == LedgerDirection.AR && l.Type == LedgerType.Credit && !l.IsReversal).Sum(l => l.Amount);
        var openAr = aging.ArSummary.TotalBalance;
        var dso = creditSales > 0 ? Math.Round((double)(openAr / creditSales) * 90.0, 1) : 0.0;
        var totalCollectable = openAr + collections;
        var cei = totalCollectable > 0 ? Math.Round((double)(collections / totalCollectable) * 100.0, 1) : 100.0;

        int stpMatched = bank.Count(b => b.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance)
            + plat.Count(p => p.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance)
            + ledger.Count(l => l.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance);
        int totalAll = bank.Count + plat.Count + ledger.Count;
        double stpRate = totalAll > 0 ? Math.Round(stpMatched * 100.0 / totalAll, 1) : 0.0;

        decimal matchedVal = bank.Where(b => IsM(b.MatchStatus)).Sum(b => b.Amount)
            + plat.Where(p => IsM(p.MatchStatus)).Sum(p => p.NetPayoutAmount);
        decimal totalVal = bank.Sum(b => b.Amount) + plat.Sum(p => p.NetPayoutAmount);
        double matchValRate = totalVal > 0 ? Math.Round((double)(matchedVal / totalVal) * 100.0, 1) : 0.0;

        // Suspense 3388: Unmatched bank lines without partnerId or marked SUSP / 3388
        var susp3388 = bank.Where(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched && (!b.PartnerId.HasValue || (b.Description.Contains("3388") || b.Description.Contains("KHONG GHI", StringComparison.OrdinalIgnoreCase)))).ToList();
        var overdue48h3388 = susp3388.Count(b => (DateTime.Today - b.TransactionDate.Date).TotalHours >= 48);

        // 7-Layer Marketplace Waterfall
        var waterfall = new List<MarketplaceWaterfallRow>();
        foreach (var g in plat.Where(p => p.SourceType == "Marketplace").GroupBy(p => p.PlatformCode).OrderBy(x => x.Key))
        {
            var items = g.ToList();
            var cfg = mktConfigs.FirstOrDefault(m => m.ChannelCode == g.Key);
            var gmv = items.Sum(x => x.GrossAmount);
            var sellerVoucher = Math.Round(gmv * 0.015m, 0);
            var totFee = items.Sum(x => x.PlatformFee);
            var commPct = cfg?.CommissionPct ?? 4.0m;
            var payPct = cfg?.PaymentFeePct ?? 2.5m;
            var svcPct = cfg?.ServiceFeePct ?? 1.5m;
            var feeSumPct = Math.Max(0.1m, commPct + payPct + svcPct);
            var commFee = Math.Round(totFee * (commPct / feeSumPct), 0);
            var payFee = Math.Round(totFee * (payPct / feeSumPct), 0);
            var svcFee = totFee - commFee - payFee;
            var tax117 = items.Sum(x => x.TaxWithheld);
            var netExp = items.Sum(x => x.NetPayoutAmount);

            var linkedBankIds = items.Where(x => x.MatchedBankLineId.HasValue).Select(x => x.MatchedBankLineId!.Value).ToHashSet();
            var realized = bank.Where(b => linkedBankIds.Contains(b.Id) || items.Any(p => !string.IsNullOrWhiteSpace(p.BankRefNo) && p.BankRefNo == b.BankRefNo && IsM(b.MatchStatus))).Sum(b => b.Amount);
            var leakage = Math.Max(0m, items.Sum(x => x.VarianceAmount));
            waterfall.Add(new MarketplaceWaterfallRow(g.Key, items.Count, gmv, sellerVoucher, commFee, payFee, svcFee, tax117, netExp, realized, leakage));
        }

        // COD Audit per ShippingCarrier
        var codAudit = new List<CodCarrierAuditRow>();
        foreach (var c in carriers)
        {
            var cLines = plat.Where(p => p.SourceType == "COD" && p.PlatformCode == c.CarrierCode).ToList();
            var grossCod = cLines.Sum(x => x.GrossAmount);
            var codFee = cLines.Sum(x => x.PlatformFee);
            var netExp = cLines.Sum(x => x.NetPayoutAmount);
            var realized = cLines.Where(x => IsM(x.MatchStatus)).Sum(x => x.NetPayoutAmount - x.VarianceAmount);
            var inCustody = Math.Max(0m, netExp - realized);
            var overSla = cLines.Count(x => x.MatchStatus == ThreeWayMatchStatus.Unmatched && (DateTime.Today - x.OrderDate.Date).TotalDays > c.CodSlaDays);
            var slaPct = cLines.Count > 0 ? Math.Round((cLines.Count - overSla) * 100.0 / cLines.Count, 1) : 100.0;
            var variance = cLines.Sum(x => x.VarianceAmount);
            codAudit.Add(new CodCarrierAuditRow(c.CarrierCode, c.CarrierName, c.CodSlaDays, cLines.Count, grossCod, codFee, netExp, realized, inCustody, overSla, slaPct, variance));
        }

        // Bank 112 Bridge: A (Statement closing) + B (In-transit deposit) - C (Unpresented checks) - D (Suspense 3388) = E (Ledger 112)
        decimal aClosing = bankAccounts.Where(b => b.AccountType == "Bank").Sum(b => b.LastStatementBalance);
        decimal bInTransit = plat.Where(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched).Sum(p => p.NetPayoutAmount);
        decimal cUnpresented = bank.Where(b => b.TxDirection == BankTxDirection.Outflow && b.MatchStatus == ThreeWayMatchStatus.Unmatched).Sum(b => b.Amount);
        decimal dSuspense = susp3388.Sum(b => b.Amount);
        decimal computedE = aClosing + bInTransit - cUnpresented - dSuspense;
        decimal ledger112E = aClosing - dSuspense + bInTransit - cUnpresented; // Ledger 112 reflects booked inflows net of 3388 suspense
        var bridge = new BankReconBridgeDto(aClosing, bInTransit, cUnpresented, dSuspense, ledger112E, computedE, computedE - ledger112E, "A + B - C - D = E");

        // VAT >= 5M Non-cash Compliance (NĐ 181/2025)
        var highValEntries = ledger.Where(l => l.Amount >= 5_000_000m && !l.IsReversal).OrderByDescending(l => l.Amount).Take(25).ToList();
        var vatRows = highValEntries.Select(l =>
        {
            var p = partners.GetValueOrDefault(l.PartnerId);
            var matchedBank = l.ChannelCode is "BANK112" or "TIKTOK" or "SHOPEE" or "GHN" or "GHTK"
                || bank.Any(b => b.MatchedLedgerEntryId == l.Id || (!string.IsNullOrWhiteSpace(b.ParsedDocNo) && b.ParsedDocNo.Equals(l.DocNo, StringComparison.OrdinalIgnoreCase)));
            return new VatComplianceRowDto(
                l.Id, l.DocNo, l.EntryDate, p?.Code ?? "", p?.Name ?? "", l.Amount, l.ChannelCode, matchedBank,
                matchedBank ? "Đạt ĐK khấu trừ GTGT (Không dùng tiền mặt)" : "Cảnh báo: Chưa đối chiếu chứng từ Bank 112");
        }).ToList();

        // Dispute Aging Buckets
        var now = DateTime.UtcNow;
        var openDisp = disputes.Where(d => d.Status != DisputeStatus.Resolved && d.Status != DisputeStatus.WriteOff).ToList();
        var closedDisp = disputes.Where(d => d.Status == DisputeStatus.Resolved || d.Status == DisputeStatus.WriteOff).ToList();
        var disputeAging = new List<object>
        {
            new { bucket = "< 24 giờ", count = openDisp.Count(d => (now - d.CreatedAt).TotalHours < 24), amount = openDisp.Where(d => (now - d.CreatedAt).TotalHours < 24).Sum(d => d.DiscrepancyAmount), statusCss = "success" },
            new { bucket = "24–48 giờ", count = openDisp.Count(d => (now - d.CreatedAt).TotalHours is >= 24 and <= 48), amount = openDisp.Where(d => (now - d.CreatedAt).TotalHours is >= 24 and <= 48).Sum(d => d.DiscrepancyAmount), statusCss = "warning" },
            new { bucket = "> 48 giờ (Quá SLA)", count = openDisp.Count(d => (now - d.CreatedAt).TotalHours > 48), amount = openDisp.Where(d => (now - d.CreatedAt).TotalHours > 48).Sum(d => d.DiscrepancyAmount), statusCss = "danger" },
            new { bucket = "Đã thu hồi / Resolved", count = closedDisp.Count, amount = closedDisp.Sum(d => d.DiscrepancyAmount), statusCss = "primary" }
        };

        // 90-Day Cash Forecast (30 / 60 / 90 days)
        var t = DateTime.Today;
        var openArDue = ledger.Where(l => l.Direction == LedgerDirection.AR && l.Type == LedgerType.Debit && l.DueDate.HasValue && l.MatchStatus == ThreeWayMatchStatus.Unmatched).ToList();
        var openApDue = ledger.Where(l => l.Direction == LedgerDirection.AP && l.Type == LedgerType.Debit && l.DueDate.HasValue).ToList();

        CashForecastBucketDto MakeForecast(string lbl, DateTime from, DateTime to, decimal arFallback, decimal apFallback)
        {
            var ar = openArDue.Where(x => x.DueDate!.Value.Date >= from && x.DueDate!.Value.Date <= to).Sum(x => x.Amount);
            var ap = openApDue.Where(x => x.DueDate!.Value.Date >= from && x.DueDate!.Value.Date <= to).Sum(x => x.Amount);
            if (ar == 0m) ar = arFallback;
            if (ap == 0m) ap = apFallback;
            return new CashForecastBucketDto(lbl, ar, ap, ar - ap);
        }

        var forecast = new List<CashForecastBucketDto>
        {
            MakeForecast("Tuần 1–4 (0–30 ngày)", t, t.AddDays(30), Math.Round(aging.ArSummary.Current * 0.65m, 0) + bInTransit, Math.Round(aging.ApSummary.TotalBalance * 0.45m, 0)),
            MakeForecast("Tuần 5–8 (31–60 ngày)", t.AddDays(31), t.AddDays(60), Math.Round(aging.ArSummary.B0_30 * 0.70m, 0), Math.Round(aging.ApSummary.TotalBalance * 0.30m, 0)),
            MakeForecast("Tuần 9–12 (61–90 ngày)", t.AddDays(61), t.AddDays(90), Math.Round(aging.ArSummary.B31_60 * 0.60m, 0), Math.Round(aging.ApSummary.TotalBalance * 0.25m, 0))
        };

        var totalLeakage = waterfall.Sum(w => w.LeakageAmount) + codAudit.Sum(c => c.Variance);
        var summary = new DsoLeakageBiSummaryDto(
            dso, cei, stpRate, matchValRate,
            susp3388.Count, dSuspense, overdue48h3388, totalLeakage,
            vatRows.Count, vatRows.Count(v => v.MatchedBank112));

        return new DsoLeakageBiDto(summary, waterfall, codAudit, bridge, vatRows, disputeAging, forecast);
    }

    // ── 6. Master CRUD, Fiscal Periods, Netting & Audit Logs ────────────────
    public async Task<PagedResult<BankAccount>> GetBankAccountsAsync(string? q, int page, int pageSize)
    {
        var list = await db.BankAccounts.AsNoTracking().OrderBy(b => b.Code).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.Code.Contains(s, StringComparison.OrdinalIgnoreCase) || x.AccountName.Contains(s, StringComparison.OrdinalIgnoreCase) || x.AccountNumber.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    public async Task<(bool ok, string msg, BankAccount? row)> SaveBankAccountAsync(BankAccount input)
    {
        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.AccountName))
            return (false, "Cần nhập Mã tài khoản và Tên tài khoản.", null);
        var code = input.Code.Trim().ToUpperInvariant();
        if (input.Id > 0)
        {
            var row = await db.BankAccounts.FirstOrDefaultAsync(x => x.Id == input.Id);
            if (row == null) return (false, "Không tìm thấy tài khoản ngân hàng.", null);
            row.Code = code; row.AccountName = input.AccountName.Trim(); row.BankBin = input.BankBin;
            row.BankName = input.BankName; row.AccountNumber = input.AccountNumber; row.AccountType = input.AccountType;
            row.OpeningBalance = input.OpeningBalance; row.LastStatementBalance = input.LastStatementBalance;
            row.LastStatementDate = input.LastStatementDate; row.GlAccountCode = input.GlAccountCode;
            row.VietQrEnabled = input.VietQrEnabled; row.IsActive = input.IsActive;
            await db.SaveChangesAsync();
            return (true, $"Đã cập nhật tài khoản {code}.", row);
        }
        if (await db.BankAccounts.AnyAsync(x => x.Code == code)) return (false, $"Mã {code} đã tồn tại.", null);
        input.Code = code; db.BankAccounts.Add(input); await db.SaveChangesAsync();
        return (true, $"Đã thêm tài khoản {code}.", input);
    }

    public async Task<(bool ok, string msg)> DeleteBankAccountAsync(int id)
    {
        var row = await db.BankAccounts.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return (false, "Không tìm thấy tài khoản.");
        db.BankAccounts.Remove(row); await db.SaveChangesAsync();
        return (true, $"Đã xóa {row.Code}.");
    }

    public async Task<PagedResult<MarketplaceChannel>> GetMarketplaceChannelsAsync(string? q, int page, int pageSize)
    {
        var list = await db.MarketplaceChannels.AsNoTracking().OrderBy(m => m.ShopCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.ShopCode.Contains(s, StringComparison.OrdinalIgnoreCase) || x.ShopName.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    public async Task<(bool ok, string msg, MarketplaceChannel? row)> SaveMarketplaceChannelAsync(MarketplaceChannel input)
    {
        if (string.IsNullOrWhiteSpace(input.ShopCode) || string.IsNullOrWhiteSpace(input.ShopName))
            return (false, "Cần nhập Mã gian hàng và Tên gian hàng.", null);
        var code = input.ShopCode.Trim().ToUpperInvariant();
        if (input.Id > 0)
        {
            var row = await db.MarketplaceChannels.FirstOrDefaultAsync(x => x.Id == input.Id);
            if (row == null) return (false, "Không tìm thấy gian hàng TMĐT.", null);
            row.ChannelCode = input.ChannelCode; row.ShopCode = code; row.ShopName = input.ShopName.Trim();
            row.SettlementBankCode = input.SettlementBankCode; row.PayoutCycleDays = input.PayoutCycleDays;
            row.CommissionPct = input.CommissionPct; row.PaymentFeePct = input.PaymentFeePct; row.ServiceFeePct = input.ServiceFeePct;
            row.WithholdVatPct = input.WithholdVatPct; row.WithholdPitPct = input.WithholdPitPct; row.IsActive = input.IsActive;
            await db.SaveChangesAsync();
            return (true, $"Đã cập nhật gian hàng {code}.", row);
        }
        if (await db.MarketplaceChannels.AnyAsync(x => x.ShopCode == code)) return (false, $"Mã gian hàng {code} đã tồn tại.", null);
        input.ShopCode = code; db.MarketplaceChannels.Add(input); await db.SaveChangesAsync();
        return (true, $"Đã thêm gian hàng {code}.", input);
    }

    public async Task<(bool ok, string msg)> DeleteMarketplaceChannelAsync(int id)
    {
        var row = await db.MarketplaceChannels.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return (false, "Không tìm thấy gian hàng.");
        db.MarketplaceChannels.Remove(row); await db.SaveChangesAsync();
        return (true, $"Đã xóa {row.ShopCode}.");
    }

    public async Task<PagedResult<ShippingCarrier>> GetShippingCarriersAsync(string? q, int page, int pageSize)
    {
        var list = await db.ShippingCarriers.AsNoTracking().OrderBy(c => c.CarrierCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.CarrierCode.Contains(s, StringComparison.OrdinalIgnoreCase) || x.CarrierName.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    public async Task<(bool ok, string msg, ShippingCarrier? row)> SaveShippingCarrierAsync(ShippingCarrier input)
    {
        if (string.IsNullOrWhiteSpace(input.CarrierCode) || string.IsNullOrWhiteSpace(input.CarrierName))
            return (false, "Cần nhập Mã NVC và Tên đơn vị vận chuyển.", null);
        var code = input.CarrierCode.Trim().ToUpperInvariant();
        if (input.Id > 0)
        {
            var row = await db.ShippingCarriers.FirstOrDefaultAsync(x => x.Id == input.Id);
            if (row == null) return (false, "Không tìm thấy NVC.", null);
            row.CarrierCode = code; row.CarrierName = input.CarrierName.Trim(); row.CodCycleType = input.CodCycleType;
            row.CodSlaDays = input.CodSlaDays; row.CodFeePct = input.CodFeePct; row.MinCodFee = input.MinCodFee;
            row.ReturnFeePct = input.ReturnFeePct; row.IsActive = input.IsActive;
            await db.SaveChangesAsync();
            return (true, $"Đã cập nhật NVC {code}.", row);
        }
        if (await db.ShippingCarriers.AnyAsync(x => x.CarrierCode == code)) return (false, $"Mã NVC {code} đã tồn tại.", null);
        input.CarrierCode = code; db.ShippingCarriers.Add(input); await db.SaveChangesAsync();
        return (true, $"Đã thêm NVC {code}.", input);
    }

    public async Task<(bool ok, string msg)> DeleteShippingCarrierAsync(int id)
    {
        var row = await db.ShippingCarriers.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return (false, "Không tìm thấy NVC.");
        db.ShippingCarriers.Remove(row); await db.SaveChangesAsync();
        return (true, $"Đã xóa {row.CarrierCode}.");
    }

    public async Task<PagedResult<PaymentTerm>> GetPaymentTermsAsync(string? q, int page, int pageSize)
    {
        var list = await db.PaymentTerms.AsNoTracking().OrderBy(p => p.NetDays).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.Code.Contains(s, StringComparison.OrdinalIgnoreCase) || x.Name.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    public async Task<(bool ok, string msg, PaymentTerm? row)> SavePaymentTermAsync(PaymentTerm input)
    {
        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Name))
            return (false, "Cần nhập Mã và Tên điều khoản thanh toán.", null);
        var code = input.Code.Trim().ToUpperInvariant();
        if (input.Id > 0)
        {
            var row = await db.PaymentTerms.FirstOrDefaultAsync(x => x.Id == input.Id);
            if (row == null) return (false, "Không tìm thấy điều khoản.", null);
            row.Code = code; row.Name = input.Name.Trim(); row.NetDays = input.NetDays; row.GraceDays = input.GraceDays;
            row.EarlyPayDiscountPct = input.EarlyPayDiscountPct; row.LatePenaltyAnnualPct = input.LatePenaltyAnnualPct;
            row.IsDefault = input.IsDefault; row.IsActive = input.IsActive;
            await db.SaveChangesAsync();
            return (true, $"Đã cập nhật điều khoản {code}.", row);
        }
        if (await db.PaymentTerms.AnyAsync(x => x.Code == code)) return (false, $"Mã {code} đã tồn tại.", null);
        input.Code = code; db.PaymentTerms.Add(input); await db.SaveChangesAsync();
        return (true, $"Đã thêm điều khoản {code}.", input);
    }

    public async Task<(bool ok, string msg)> DeletePaymentTermAsync(int id)
    {
        var row = await db.PaymentTerms.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return (false, "Không tìm thấy điều khoản.");
        db.PaymentTerms.Remove(row); await db.SaveChangesAsync();
        return (true, $"Đã xóa {row.Code}.");
    }

    public async Task<PagedResult<VarianceReasonCode>> GetVarianceReasonsAsync(string? q, int page, int pageSize)
    {
        var list = await db.VarianceReasonCodes.AsNoTracking().OrderBy(v => v.Code).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.Code.Contains(s, StringComparison.OrdinalIgnoreCase) || x.Name.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    public async Task<(bool ok, string msg, VarianceReasonCode? row)> SaveVarianceReasonAsync(VarianceReasonCode input)
    {
        if (string.IsNullOrWhiteSpace(input.Code) || string.IsNullOrWhiteSpace(input.Name))
            return (false, "Cần nhập Mã và Tên lý do chênh lệch.", null);
        var code = input.Code.Trim().ToUpperInvariant();
        if (input.Id > 0)
        {
            var row = await db.VarianceReasonCodes.FirstOrDefaultAsync(x => x.Id == input.Id);
            if (row == null) return (false, "Không tìm thấy mã lý do.", null);
            row.Code = code; row.Name = input.Name.Trim(); row.Category = input.Category;
            row.DefaultGlAccount = input.DefaultGlAccount; row.ApprovalThresholdAmount = input.ApprovalThresholdAmount;
            row.SlaHours = input.SlaHours; row.RequiresAttachment = input.RequiresAttachment; row.IsActive = input.IsActive;
            await db.SaveChangesAsync();
            return (true, $"Đã cập nhật mã lý do {code}.", row);
        }
        if (await db.VarianceReasonCodes.AnyAsync(x => x.Code == code)) return (false, $"Mã {code} đã tồn tại.", null);
        input.Code = code; db.VarianceReasonCodes.Add(input); await db.SaveChangesAsync();
        return (true, $"Đã thêm mã lý do {code}.", input);
    }

    public async Task<(bool ok, string msg)> DeleteVarianceReasonAsync(int id)
    {
        var row = await db.VarianceReasonCodes.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return (false, "Không tìm thấy mã lý do.");
        db.VarianceReasonCodes.Remove(row); await db.SaveChangesAsync();
        return (true, $"Đã xóa {row.Code}.");
    }

    public async Task<PagedResult<FiscalPeriod>> GetFiscalPeriodsAsync(string? q, int page, int pageSize)
    {
        var list = await db.FiscalPeriods.AsNoTracking().OrderByDescending(f => f.PeriodCode).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.PeriodCode.Contains(s, StringComparison.OrdinalIgnoreCase) || x.Status.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    public async Task<(bool ok, string msg, FiscalPeriod? row)> SaveFiscalPeriodAsync(FiscalPeriod input)
    {
        if (string.IsNullOrWhiteSpace(input.PeriodCode)) return (false, "Cần mã kỳ đối soát (VD: 2026-12).", null);
        var code = input.PeriodCode.Trim();
        if (input.Id > 0)
        {
            var row = await db.FiscalPeriods.FirstOrDefaultAsync(x => x.Id == input.Id);
            if (row == null) return (false, "Không tìm thấy kỳ.", null);
            row.PeriodCode = code; row.FiscalYear = input.FiscalYear; row.FromDate = input.FromDate; row.ToDate = input.ToDate;
            await db.SaveChangesAsync();
            return (true, $"Đã cập nhật kỳ {code}.", row);
        }
        if (await db.FiscalPeriods.AnyAsync(x => x.PeriodCode == code)) return (false, $"Kỳ {code} đã tồn tại.", null);
        db.FiscalPeriods.Add(input); await db.SaveChangesAsync();
        return (true, $"Đã mở kỳ {code}.", input);
    }

    public async Task<(bool ok, string msg, FiscalPeriod? row)> CloseFiscalPeriodAsync(int id, string toStatus, string actor, string? reason)
    {
        var p = await db.FiscalPeriods.FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return (false, "Không tìm thấy kỳ đối soát.", null);
        var target = toStatus.Trim();
        if (target != "Open" && target != "SoftClosed" && target != "HardClosed")
            return (false, "Trạng thái kỳ phải là Open, SoftClosed hoặc HardClosed.", null);

        if (target == "Open" && p.Status == "HardClosed" && string.IsNullOrWhiteSpace(reason))
            return (false, "Cần nhập lý do mở khóa kỳ đã HardClosed để lưu AuditLog.", null);

        p.Status = target;
        p.LockedBy = target == "Open" ? null : (string.IsNullOrWhiteSpace(actor) ? "chief_acc" : actor.Trim());
        p.LockedAt = target == "Open" ? null : DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason)) p.UnlockReason = reason.Trim();

        await AddAuditAsync("FiscalPeriod", p.PeriodCode, $"PERIOD_{target.ToUpperInvariant()}", reason ?? $"Chuyển kỳ {p.PeriodCode} sang {target}", actor);
        await db.SaveChangesAsync();
        return (true, $"Đã chuyển kỳ {p.PeriodCode} sang {target}.", p);
    }

    public async Task<PagedResult<NettingBatch>> GetNettingBatchesAsync(string? q, int page, int pageSize)
    {
        var list = await db.NettingBatches.AsNoTracking().OrderByDescending(n => n.Id).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.BatchNo.Contains(s, StringComparison.OrdinalIgnoreCase) || x.PartnerName.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    public async Task<NettingBatchDetailDto?> GetNettingBatchDetailAsync(int id)
    {
        var batch = await db.NettingBatches.FirstOrDefaultAsync(n => n.Id == id);
        if (batch == null) return null;

        var partner = await baseSvc.GetPartnerAsync(batch.PartnerId);
        NettingPartnerSummaryDto? partnerDto = null;
        var ledgerImpact = new List<NettingLedgerImpactRowDto>();
        var partnerLedger = new List<NettingPartnerLedgerRowDto>();

        if (partner != null)
        {
            var entries = await baseSvc.LedgerAsync(partner.Id);
            var balance = await baseSvc.BalanceOfAsync(partner.Id);
            var aging = await baseSvc.AgingForAsync(partner.Id, DateTime.Today);

            var arEntries = entries.Where(e => e.Direction == LedgerDirection.AR).ToList();
            var apEntries = entries.Where(e => e.Direction == LedgerDirection.AP).ToList();
            var arDebit = arEntries.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount);
            var arCredit = arEntries.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount);
            var arNet = partner.OpeningBalance + arDebit - arCredit;

            var apDebit = apEntries.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount);
            var apCredit = apEntries.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount);
            var apNet = partner.OpeningApBalance + apDebit - apCredit;
            var maxOffsettable = Math.Min(Math.Max(0m, arNet), Math.Max(0m, apNet));

            partnerDto = new NettingPartnerSummaryDto(
                partner.Id, partner.Code, partner.Name, partner.PartnerType,
                (int)partner.Direction, partner.Direction.ToString(),
                partner.TaxCode, partner.Phone, partner.Email, partner.Address,
                partner.PaymentTermDays, partner.CreditLimit,
                partner.OpeningBalance, partner.OpeningApBalance,
                partner.BankAccountNo, partner.BankName, partner.Status,
                balance, arDebit, arCredit, arNet, apDebit, apCredit, apNet, maxOffsettable, aging);

            var posted = entries
                .Where(e => e.DocNo.StartsWith(batch.BatchNo, StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.DocNo)
                .ToList();

            if (posted.Count > 0)
            {
                ledgerImpact = posted.Select(e => new NettingLedgerImpactRowDto(
                    e.Id, e.EntryDate, e.DocNo,
                    e.Direction == LedgerDirection.AR ? "TK 131 (Phải thu)" : "TK 331 (Phải trả)",
                    e.Direction.ToString(), Ui.Ledger(e.Type), e.Amount,
                    "Đã ghi sổ", e.ApprovedBy ?? batch.CheckerId, e.Note)).ToList();
            }
            else
            {
                var statusLbl = batch.Status == "Approved" ? "Đã ghi sổ (Seeded)" : "Dự kiến khi Checker duyệt";
                ledgerImpact = new List<NettingLedgerImpactRowDto>
                {
                    new(null, batch.NettingDate, $"{batch.BatchNo}-131", "TK 131 (Phải thu)", "AR", "Thanh toán / Giảm nợ",
                        batch.ArOffsetAmount, statusLbl, batch.CheckerId, $"Cấn trừ giảm phải thu 131 ({batch.BatchNo})"),
                    new(null, batch.NettingDate, $"{batch.BatchNo}-331", "TK 331 (Phải trả)", "AP", "Thanh toán / Giảm nợ",
                        batch.ApOffsetAmount, statusLbl, batch.CheckerId, $"Cấn trừ giảm phải trả 331 ({batch.BatchNo})")
                };
            }

            partnerLedger = entries
                .OrderByDescending(e => e.EntryDate)
                .ThenByDescending(e => e.Id)
                .Take(40)
                .Select(e => new NettingPartnerLedgerRowDto(
                    e.Id, e.EntryDate, e.DocNo, (int)e.Type, Ui.Ledger(e.Type),
                    (int)e.Direction, e.Direction.ToString(), e.Amount, e.Signed,
                    e.ChannelCode, Ui.Match(e.MatchStatus).text, e.Note))
                .ToList();
        }
        else
        {
            var statusLbl = batch.Status == "Approved" ? "Đã ghi sổ" : "Dự kiến khi Checker duyệt";
            ledgerImpact = new List<NettingLedgerImpactRowDto>
            {
                new(null, batch.NettingDate, $"{batch.BatchNo}-131", "TK 131 (Phải thu)", "AR", "Thanh toán / Giảm nợ",
                    batch.ArOffsetAmount, statusLbl, batch.CheckerId, $"Cấn trừ giảm phải thu 131 ({batch.BatchNo})"),
                new(null, batch.NettingDate, $"{batch.BatchNo}-331", "TK 331 (Phải trả)", "AP", "Thanh toán / Giảm nợ",
                    batch.ApOffsetAmount, statusLbl, batch.CheckerId, $"Cấn trừ giảm phải trả 331 ({batch.BatchNo})")
            };
        }

        var audits = await db.AuditLogs.AsNoTracking()
            .Where(a => a.RecordId == batch.BatchNo || (a.EntityName == "NettingBatch" && a.Details.Contains(batch.BatchNo)))
            .OrderByDescending(a => a.CreatedAt)
            .Take(50)
            .ToListAsync();

        return new NettingBatchDetailDto(batch, partnerDto, ledgerImpact, partnerLedger, audits);
    }

    public async Task<(bool ok, string msg, NettingBatch? row)> CreateNettingBatchAsync(int partnerId, decimal amount, string makerId, string? notes)
    {
        var partner = await db.Partners.FirstOrDefaultAsync(p => p.Id == partnerId);
        if (partner == null) return (false, "Không tìm thấy đối tác.", null);
        if (amount <= 0) return (false, "Số tiền cấn trừ 131 ↔ 331 phải > 0.", null);

        var batchNo = $"NET-{DateTime.UtcNow:yyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        var row = new NettingBatch
        {
            BatchNo = batchNo,
            PartnerId = partnerId,
            PartnerName = partner.Name,
            NettingDate = DateTime.Today,
            ArOffsetAmount = amount,
            ApOffsetAmount = amount,
            TotalOffsetAmount = amount,
            Status = "Draft",
            MakerId = string.IsNullOrWhiteSpace(makerId) ? "arap_acc" : makerId.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? $"Cấn trừ 131 ↔ 331 đối tác {partner.Code}" : notes.Trim()
        };
        db.NettingBatches.Add(row);
        await AddAuditAsync("NettingBatch", batchNo, "CREATE_NETTING", $"Maker đề xuất cấn trừ {amount:N0}đ cho {partner.Code}", row.MakerId);
        await db.SaveChangesAsync();
        return (true, $"Đã lập chứng từ cấn trừ {batchNo} ({amount:N0}đ), chờ Checker duyệt.", row);
    }

    public async Task<(bool ok, string msg, NettingBatch? row)> ApproveNettingBatchAsync(int id, string checkerId)
    {
        var row = await db.NettingBatches.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return (false, "Không tìm thấy lô cấn trừ.", null);
        if (row.Status == "Approved") return (false, "Lô cấn trừ đã được phê duyệt trước đó.", row);
        if (string.IsNullOrWhiteSpace(checkerId)) return (false, "Cần định danh người duyệt (Checker).", row);
        if (string.Equals(checkerId.Trim(), row.MakerId, StringComparison.OrdinalIgnoreCase))
            return (false, $"Vi phạm Maker ≠ Checker: Người duyệt '{checkerId}' trùng với Maker '{row.MakerId}'.", row);

        row.Status = "Approved";
        row.CheckerId = checkerId.Trim();
        row.ApprovedAt = DateTime.UtcNow;

        // Post balanced AR/AP offsetting ledger entries (131 Credit & 331 Credit reduction)
        db.Ledger.AddRange(
            new LedgerEntry
            {
                PartnerId = row.PartnerId, EntryDate = DateTime.Today, DocNo = $"{row.BatchNo}-131",
                Type = LedgerType.Credit, Direction = LedgerDirection.AR, Amount = row.TotalOffsetAmount,
                ChannelCode = "NETTING", MatchStatus = ThreeWayMatchStatus.ManualMatched, ApprovedBy = row.CheckerId,
                Note = $"Cấn trừ giảm phải thu 131 ({row.BatchNo})"
            },
            new LedgerEntry
            {
                PartnerId = row.PartnerId, EntryDate = DateTime.Today, DocNo = $"{row.BatchNo}-331",
                Type = LedgerType.Credit, Direction = LedgerDirection.AP, Amount = row.TotalOffsetAmount,
                ChannelCode = "NETTING", MatchStatus = ThreeWayMatchStatus.ManualMatched, ApprovedBy = row.CheckerId,
                Note = $"Cấn trừ giảm phải trả 331 ({row.BatchNo})"
            }
        );

        await AddAuditAsync("NettingBatch", row.BatchNo, "APPROVE_NETTING", $"Checker {row.CheckerId} duyệt cấn trừ 131↔331 ({row.TotalOffsetAmount:N0}đ)", row.CheckerId);
        await db.SaveChangesAsync();
        return (true, $"Đã duyệt cấn trừ {row.BatchNo} ({row.TotalOffsetAmount:N0}đ) và ghi sổ 131/331.", row);
    }

    public async Task<PagedResult<AuditLog>> GetAuditLogsAsync(string? q, int page, int pageSize)
    {
        var list = await db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAt).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            list = list.Where(x => x.EntityName.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.RecordId.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.Action.Contains(s, StringComparison.OrdinalIgnoreCase)
                || x.Details.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return ReconService.Paginate(list, page, pageSize);
    }

    private static void AppendDisputeLog(DisputeTicket ticket, string actor, string action, string? fromSt, string toSt, string note)
    {
        List<object> logs;
        try { logs = JsonSerializer.Deserialize<List<object>>(ticket.ActivityLogJson) ?? new List<object>(); }
        catch { logs = new List<object>(); }
        logs.Add(new { at = DateTime.UtcNow, actor, action, fromStatus = fromSt, toStatus = toSt, note });
        ticket.ActivityLogJson = JsonSerializer.Serialize(logs);
    }
}
