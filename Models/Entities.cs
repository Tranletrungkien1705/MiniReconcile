namespace MiniReconcile.Models;

public interface IOrgOwned { Guid OrgId { get; set; } }

public enum LedgerType { Debit = 0, Credit = 1 }          // Debit = ghi nợ; Credit = thanh toán
public enum LedgerDirection { AR = 0, AP = 1, Both = 2 }  // AR = Phải thu (131), AP = Phải trả (331)
public enum StatementStatus { Draft = 0, Sent = 1, Confirmed = 2, Disputed = 3, Closed = 4 }
public enum ThreeWayMatchStatus { Unmatched = 0, AutoMatched = 1, MatchedWithTolerance = 2, ManualMatched = 3, Disputed = 4 }
public enum DisputeStatus { Unmatched = 0, Investigating = 1, Disputed = 2, Resolved = 3, WriteOff = 4 }
public enum BankTxDirection { Inflow = 0, Outflow = 1 }

public class Org
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "HQ-HN";
    public string Name { get; set; } = "";
    public string? TaxCode { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string AccountingStandard { get; set; } = "TT200";
    public string DefaultCurrency { get; set; } = "VND";
    public string? LegalRepName { get; set; }
    public string ApiKey { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Partner : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string PartnerType { get; set; } = "Dealer";   // Dealer / Marketplace / Carrier / Supplier / Insurer / B2B
    public LedgerDirection Direction { get; set; } = LedgerDirection.AR;
    public string? TaxCode { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public int PaymentTermDays { get; set; } = 30;
    public decimal CreditLimit { get; set; }
    public decimal OpeningBalance { get; set; }           // Dư nợ AR đầu kỳ mang sang (dương = đối tác nợ mình)
    public decimal OpeningApBalance { get; set; }         // Dư nợ AP đầu kỳ mang sang (dương = mình nợ NCC/NVC)
    public DateTime? OpeningApDueDate { get; set; }
    public string? BankAccountNo { get; set; }
    public string? BankName { get; set; }
    public string Status { get; set; } = "Active";        // Active / CreditHold / Inactive
    public string? ImageUrl { get; set; }
    public string? VideoUrl { get; set; }
    public string? PdfUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<LedgerEntry> Entries { get; set; } = new();
}

public class LedgerEntry : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public int PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public DateTime EntryDate { get; set; } = DateTime.Today;
    public string DocNo { get; set; } = "";               // Số chứng từ (hóa đơn / phiếu thu / UNC)
    public LedgerType Type { get; set; }
    public LedgerDirection Direction { get; set; } = LedgerDirection.AR;
    public decimal Amount { get; set; }
    public DateTime? DueDate { get; set; }                // Hạn thanh toán (với ghi nợ)
    public string? Note { get; set; }
    public int? StatementId { get; set; }                 // Đã đưa vào bảng đối soát nào (đóng băng)
    public string ChannelCode { get; set; } = "ERP";      // ERP / SHOPEE / TIKTOK / GHTK / GHN / BANK112 / VNPAY
    public ThreeWayMatchStatus MatchStatus { get; set; } = ThreeWayMatchStatus.Unmatched;
    public string? MatchGroupCode { get; set; }
    public string? ExternalRef { get; set; }
    public bool IsReversal { get; set; }
    public int? ReversalOfEntryId { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public decimal Signed => Type == LedgerType.Debit ? Amount : -Amount;
}

public class Statement : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string No { get; set; } = "";
    public int PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal OpeningBalance { get; set; }           // Dư nợ đầu kỳ (đóng băng)
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal ClosingBalance { get; set; }           // = Opening + Debit - Credit
    public StatementStatus Status { get; set; } = StatementStatus.Draft;
    public DateTime? ConfirmedAt { get; set; }
    public string? DisputeNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class BankStatementLine : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BankCode { get; set; } = "VCB";         // VCB / TCB / ACB / MB / VPB / VNPAY / MOMO
    public string AccountNumber { get; set; } = "";
    public DateTime TransactionDate { get; set; } = DateTime.Today;
    public DateTime ValueDate { get; set; } = DateTime.Today;
    public string BankRefNo { get; set; } = "";
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public string? PartnerCode { get; set; }
    public string? CounterpartyName { get; set; }
    public string Description { get; set; } = "";
    public BankTxDirection TxDirection { get; set; } = BankTxDirection.Inflow;
    public decimal Amount { get; set; }
    public string? ParsedDocNo { get; set; }
    public ThreeWayMatchStatus MatchStatus { get; set; } = ThreeWayMatchStatus.Unmatched;
    public string? MatchedGroupCode { get; set; }
    public int? MatchedLedgerEntryId { get; set; }
    public int? MatchedCodLineId { get; set; }
    public decimal VarianceAmount { get; set; }
    public string? DedupHash { get; set; }
    public int? ImportBatchId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class PlatformCodLine : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string SourceType { get; set; } = "Marketplace"; // Marketplace / COD / PaymentGateway
    public string PlatformCode { get; set; } = "SHOPEE";    // SHOPEE / TIKTOK / LAZADA / GHTK / GHN / VNPAY / MOMO
    public string OrderCode { get; set; } = "";
    public string? TrackingNo { get; set; }
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public DateTime OrderDate { get; set; } = DateTime.Today;
    public DateTime SettlementDate { get; set; } = DateTime.Today;
    public decimal GrossAmount { get; set; }
    public decimal PlatformFee { get; set; }
    public decimal TaxWithheld { get; set; }
    public decimal NetPayoutAmount { get; set; }
    public string? BankRefNo { get; set; }
    public ThreeWayMatchStatus MatchStatus { get; set; } = ThreeWayMatchStatus.Unmatched;
    public string? MatchedGroupCode { get; set; }
    public int? MatchedBankLineId { get; set; }
    public int? MatchedLedgerEntryId { get; set; }
    public decimal VarianceAmount { get; set; }
    public string? DiscrepancyReason { get; set; }
    public string? DedupHash { get; set; }
    public int? ImportBatchId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class MatchingToleranceRule : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Scope { get; set; } = "All";              // All / Bank / Marketplace / COD / PaymentGateway
    public int Priority { get; set; } = 1;
    public decimal MaxAmountToleranceVnd { get; set; } = 5000m;
    public decimal MaxPctTolerance { get; set; } = 0.5m;
    public int DateWindowDays { get; set; } = 3;
    public bool AutoWriteOffFeeDiff { get; set; } = true;
    public string GlAccountCode { get; set; } = "6425";
    public string? RefRegexPattern { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class DisputeTicket : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string TicketNo { get; set; } = "";
    public string Title { get; set; } = "";
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public string? PartnerCode { get; set; }
    public string? PartnerName { get; set; }
    public string SourceChannel { get; set; } = "Shopee";    // Bank / Shopee / TikTok / GHTK / GHN / VNPay / Ledger / Statement
    public string? RefDocNo { get; set; }
    public int? StatementId { get; set; }
    public int? BankLineId { get; set; }
    public int? PlatformCodLineId { get; set; }
    public int? LedgerEntryId { get; set; }
    public string? MatchGroupCode { get; set; }
    public decimal DiscrepancyAmount { get; set; }
    public string ReasonCode { get; set; } = "FEE_DIFF";    // FEE_DIFF / MISSING_COD / SHORT_PAY / BANK_FEE / UNIDENTIFIED / VAT_DIFF / OTHER
    public DisputeStatus Status { get; set; } = DisputeStatus.Unmatched;
    public DateTime SlaDueAt { get; set; } = DateTime.UtcNow.AddHours(48);
    public string? AssignedTo { get; set; }
    public string? WriteOffGlCode { get; set; }
    public string? ResolutionNote { get; set; }
    public string ApprovalStatus { get; set; } = "None";     // None / PendingChecker / Approved / Rejected
    public string? MakerId { get; set; }
    public string? CheckerId { get; set; }
    public string? ProposedWriteOffGl { get; set; }
    public decimal ProposedAmount { get; set; }
    public int? AdjustmentEntryId { get; set; }
    public string ActivityLogJson { get; set; } = "[]";
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

// ==================== Wave 2 & 3 Enterprise Entities ====================

public class ImportBatch : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BatchNo { get; set; } = "";
    public string SourceType { get; set; } = "Bank"; // Bank | COD | Marketplace | PaymentGateway
    public string ChannelCode { get; set; } = "VCB";
    public string FileName { get; set; } = "";
    public string FileHashSha256 { get; set; } = "";
    public int TotalRows { get; set; }
    public int ImportedRows { get; set; }
    public int DuplicateRows { get; set; }
    public decimal TotalAmount { get; set; }
    public string ImportedBy { get; set; } = "recon_ops";
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}

public class BankAccount : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string AccountName { get; set; } = "";
    public string BankBin { get; set; } = "970436";
    public string BankName { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string AccountType { get; set; } = "Bank"; // Bank | EWallet | PaymentGateway
    public string Currency { get; set; } = "VND";
    public decimal OpeningBalance { get; set; }
    public decimal LastStatementBalance { get; set; }
    public DateTime? LastStatementDate { get; set; }
    public string GlAccountCode { get; set; } = "1121";
    public bool VietQrEnabled { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public class MarketplaceChannel : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string ChannelCode { get; set; } = "SHOPEE"; // SHOPEE | TIKTOK | LAZADA
    public string ShopCode { get; set; } = "";
    public string ShopName { get; set; } = "";
    public int? PartnerId { get; set; }
    public string SettlementBankCode { get; set; } = "VCB";
    public int PayoutCycleDays { get; set; } = 7;
    public decimal CommissionPct { get; set; }
    public decimal PaymentFeePct { get; set; }
    public decimal ServiceFeePct { get; set; }
    public decimal WithholdVatPct { get; set; } = 1.0m; // NĐ 117/2025
    public decimal WithholdPitPct { get; set; } = 0.5m;
    public bool IsActive { get; set; } = true;
}

public class ShippingCarrier : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string CarrierCode { get; set; } = "GHN";
    public string CarrierName { get; set; } = "";
    public int? PartnerId { get; set; }
    public string CodCycleType { get; set; } = "T+3";
    public int CodSlaDays { get; set; } = 3;
    public decimal CodFeePct { get; set; } = 1.0m;
    public decimal MinCodFee { get; set; } = 15_000m;
    public decimal ReturnFeePct { get; set; } = 50m;
    public bool IsActive { get; set; } = true;
}

public class PaymentTerm : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "NET30";
    public string Name { get; set; } = "";
    public int NetDays { get; set; } = 30;
    public int GraceDays { get; set; } = 3;
    public decimal EarlyPayDiscountPct { get; set; }
    public decimal LatePenaltyAnnualPct { get; set; } = 12m;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

public class VarianceReasonCode : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "Fee"; // Fee | Dispute | Tax | FX | WriteOff
    public string DefaultGlAccount { get; set; } = "6425";
    public decimal ApprovalThresholdAmount { get; set; } = 500_000m;
    public int SlaHours { get; set; } = 48;
    public bool RequiresAttachment { get; set; }
    public bool IsActive { get; set; } = true;
}

public class FiscalPeriod : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string PeriodCode { get; set; } = "";
    public int FiscalYear { get; set; } = DateTime.Today.Year;
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string Status { get; set; } = "Open"; // Open | SoftClosed | HardClosed
    public string? LockedBy { get; set; }
    public DateTime? LockedAt { get; set; }
    public string? UnlockReason { get; set; }
}

public class NettingBatch : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string BatchNo { get; set; } = "";
    public int PartnerId { get; set; }
    public string PartnerName { get; set; } = "";
    public DateTime NettingDate { get; set; } = DateTime.Today;
    public decimal ArOffsetAmount { get; set; }
    public decimal ApOffsetAmount { get; set; }
    public decimal TotalOffsetAmount { get; set; }
    public string Status { get; set; } = "Draft"; // Draft | Approved
    public string MakerId { get; set; } = "arap_acc";
    public string? CheckerId { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Notes { get; set; }
}

public class PartnerPortalToken : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public int StatementId { get; set; }
    public int PartnerId { get; set; }
    public string Token { get; set; } = "";
    public string OtpCode { get; set; } = "";
    public int OtpAttempts { get; set; }
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(7);
    public DateTime? ViewedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public string? ClientIp { get; set; }
    public string Status { get; set; } = "Active"; // Active | Confirmed | Disputed | Expired
}

public class AuditLog : IOrgOwned
{
    public int Id { get; set; }
    public Guid OrgId { get; set; }
    public string EntityName { get; set; } = "";
    public string RecordId { get; set; } = "";
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
    public string Actor { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
