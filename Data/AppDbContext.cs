using Microsoft.EntityFrameworkCore;
using MiniReconcile.Models;

namespace MiniReconcile.Data;

public class AppDbContext : DbContext
{
    private readonly Guid _orgId;
    internal Guid AgingReadScopeOrgId => _orgId;
    private readonly ITenantContext _tenant;
    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenant) : base(options) => (_orgId, _tenant) = (tenant.OrgId, tenant);

    public DbSet<Org> Orgs => Set<Org>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<LedgerEntry> Ledger => Set<LedgerEntry>();
    public DbSet<Statement> Statements => Set<Statement>();
    public DbSet<BankStatementLine> BankStatementLines => Set<BankStatementLine>();
    public DbSet<PlatformCodLine> PlatformCodLines => Set<PlatformCodLine>();
    public DbSet<MatchingToleranceRule> MatchingToleranceRules => Set<MatchingToleranceRule>();
    public DbSet<DisputeTicket> DisputeTickets => Set<DisputeTicket>();

    // Wave 2 & 3 DbSets
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<MarketplaceChannel> MarketplaceChannels => Set<MarketplaceChannel>();
    public DbSet<ShippingCarrier> ShippingCarriers => Set<ShippingCarrier>();
    public DbSet<PaymentTerm> PaymentTerms => Set<PaymentTerm>();
    public DbSet<VarianceReasonCode> VarianceReasonCodes => Set<VarianceReasonCode>();
    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();
    public DbSet<NettingBatch> NettingBatches => Set<NettingBatch>();
    public DbSet<PartnerPortalToken> PartnerPortalTokens => Set<PartnerPortalToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        if (Database.IsNpgsql()) b.HasDefaultSchema("minirec");

        b.Entity<Org>(e => e.HasIndex(x => x.ApiKey).IsUnique());

        b.Entity<Partner>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            e.Property(x => x.OpeningApBalance).HasPrecision(18, 2);
            e.Property(x => x.CreditLimit).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<LedgerEntry>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Ignore(x => x.Signed);
            e.HasIndex(x => new { x.OrgId, x.PartnerId });
            e.HasOne(x => x.Partner).WithMany(x => x.Entries).HasForeignKey(x => x.PartnerId);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<Statement>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.No }).IsUnique();
            e.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            e.Property(x => x.TotalDebit).HasPrecision(18, 2);
            e.Property(x => x.TotalCredit).HasPrecision(18, 2);
            e.Property(x => x.ClosingBalance).HasPrecision(18, 2);
            e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<BankStatementLine>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.BankRefNo });
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.VarianceAmount).HasPrecision(18, 2);
            e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.SetNull);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<PlatformCodLine>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.PlatformCode, x.OrderCode });
            e.Property(x => x.GrossAmount).HasPrecision(18, 2);
            e.Property(x => x.PlatformFee).HasPrecision(18, 2);
            e.Property(x => x.TaxWithheld).HasPrecision(18, 2);
            e.Property(x => x.NetPayoutAmount).HasPrecision(18, 2);
            e.Property(x => x.VarianceAmount).HasPrecision(18, 2);
            e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.SetNull);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<MatchingToleranceRule>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.Property(x => x.MaxAmountToleranceVnd).HasPrecision(18, 2);
            e.Property(x => x.MaxPctTolerance).HasPrecision(6, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<DisputeTicket>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.TicketNo }).IsUnique();
            e.Property(x => x.DiscrepancyAmount).HasPrecision(18, 2);
            e.Property(x => x.ProposedAmount).HasPrecision(18, 2);
            e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.SetNull);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });

        b.Entity<ImportBatch>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.BatchNo }).IsUnique();
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<BankAccount>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            e.Property(x => x.LastStatementBalance).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<MarketplaceChannel>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.ShopCode }).IsUnique();
            e.Property(x => x.CommissionPct).HasPrecision(6, 2);
            e.Property(x => x.PaymentFeePct).HasPrecision(6, 2);
            e.Property(x => x.ServiceFeePct).HasPrecision(6, 2);
            e.Property(x => x.WithholdVatPct).HasPrecision(6, 2);
            e.Property(x => x.WithholdPitPct).HasPrecision(6, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<ShippingCarrier>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.CarrierCode }).IsUnique();
            e.Property(x => x.CodFeePct).HasPrecision(6, 2);
            e.Property(x => x.MinCodFee).HasPrecision(18, 2);
            e.Property(x => x.ReturnFeePct).HasPrecision(6, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<PaymentTerm>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.Property(x => x.EarlyPayDiscountPct).HasPrecision(6, 2);
            e.Property(x => x.LatePenaltyAnnualPct).HasPrecision(6, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<VarianceReasonCode>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.Code }).IsUnique();
            e.Property(x => x.ApprovalThresholdAmount).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<FiscalPeriod>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.PeriodCode }).IsUnique();
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<NettingBatch>(e =>
        {
            e.HasIndex(x => new { x.OrgId, x.BatchNo }).IsUnique();
            e.Property(x => x.ArOffsetAmount).HasPrecision(18, 2);
            e.Property(x => x.ApOffsetAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalOffsetAmount).HasPrecision(18, 2);
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<PartnerPortalToken>(e =>
        {
            e.HasIndex(x => x.Token).IsUnique();
            e.HasQueryFilter(x => x.OrgId == _orgId);
        });
        b.Entity<AuditLog>(e => e.HasQueryFilter(x => x.OrgId == _orgId));
    }

    public override int SaveChanges() { StampOrg(); return base.SaveChanges(); }
    public override Task<int> SaveChangesAsync(CancellationToken ct = default) { StampOrg(); return base.SaveChangesAsync(ct); }
    /// <summary>Việc nền hoặc link công khai có mã bí mật: ghi thay cho đúng tổ chức sở hữu bản ghi vừa đọc.</summary>
    public void ActAs(Guid orgId) => _tenant.OrgId = orgId;

    private void StampOrg()
    {
        // Nhật ký luôn kèm tài khoản đăng nhập thật bên cạnh vai người dùng tự chọn trên màn hình.
        if (_tenant.UserName is { } who)
            foreach (var log in ChangeTracker.Entries<AuditLog>())
                if (log.State == EntityState.Added && !log.Entity.Actor.Contains(who))
                    log.Entity.Actor = string.IsNullOrWhiteSpace(log.Entity.Actor) ? who : $"{log.Entity.Actor} ({who})";
        foreach (var e in ChangeTracker.Entries<IOrgOwned>())
            if (e.State == EntityState.Added) e.Entity.OrgId = _tenant.OrgId;   // không nhận mã tổ chức từ thân yêu cầu
            else if (e.State == EntityState.Modified && e.Property(x => x.OrgId).IsModified) e.Entity.OrgId = e.Property(x => x.OrgId).OriginalValue;
    }
}
