using System.Text;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Controllers;
using MiniReconcile.Data;
using MiniReconcile.Models;
using MiniReconcile.Services;
using Xunit;

namespace MiniReconcile.Tests;

public class Phase2HWorkflowTests
{
    private static (AppDbContext db, ReconService svc, ReconExportService exp, SqliteConnection conn) NewHarness()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var tenant = new TenantContext { OrgId = TenantContext.DefaultOrgId };
        var db = new AppDbContext(opt, tenant);
        db.Database.EnsureCreated();
        var svc = new ReconService(db);
        return (db, svc, new ReconExportService(db, svc, tenant), conn);
    }

    [Fact]
    public async Task AgingReport_ComputesArApBuckets_And_Tt48ProvisionRates()
    {
        var (db, svc, exp, conn) = NewHarness();
        using (conn)
        {
            var t = DateTime.Today;
            var arPid = await svc.CreatePartnerAsync(new Partner
            {
                Code = "AR-TT48", Name = "Đại lý Quá hạn Đa bậc",
                PartnerType = "Dealer", Direction = LedgerDirection.AR
            });
            var apPid = await svc.CreatePartnerAsync(new Partner
            {
                Code = "AP-SUP", Name = "Nhà cung cấp Cước",
                PartnerType = "Supplier", Direction = LedgerDirection.AP,
                OpeningApBalance = 10_000_000m, OpeningApDueDate = t.AddDays(-45) // 31-60N AP
            });

            // Explicit AR invoices across 0-30, 31-60, 61-90, >90 & TT48 tiers (0%, 30%, 50%, 70%, 100%)
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = arPid, DocNo = "AR-01", Type = LedgerType.Debit, Amount = 1_000_000m, EntryDate = t.AddDays(-20), DueDate = t.AddDays(-15) });      // 0-30N -> 0%
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = arPid, DocNo = "AR-02", Type = LedgerType.Debit, Amount = 2_000_000m, EntryDate = t.AddDays(-50), DueDate = t.AddDays(-40) });      // 31-60N -> 0%
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = arPid, DocNo = "AR-03", Type = LedgerType.Debit, Amount = 3_000_000m, EntryDate = t.AddDays(-80), DueDate = t.AddDays(-70) });      // 61-90N -> 0%
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = arPid, DocNo = "AR-04", Type = LedgerType.Debit, Amount = 10_000_000m, EntryDate = t.AddDays(-220), DueDate = t.AddDays(-200) });   // 181-365N -> 30% = 3,000,000
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = arPid, DocNo = "AR-05", Type = LedgerType.Debit, Amount = 10_000_000m, EntryDate = t.AddDays(-420), DueDate = t.AddDays(-400) });   // 1-2Y -> 50% = 5,000,000
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = arPid, DocNo = "AR-06", Type = LedgerType.Debit, Amount = 10_000_000m, EntryDate = t.AddDays(-820), DueDate = t.AddDays(-800) });   // 2-3Y -> 70% = 7,000,000
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = arPid, DocNo = "AR-07", Type = LedgerType.Debit, Amount = 10_000_000m, EntryDate = t.AddDays(-1220), DueDate = t.AddDays(-1200) }); // >=3Y -> 100% = 10,000,000

            await svc.AddEntryAsync(new LedgerEntry { PartnerId = apPid, DocNo = "AP-01", Type = LedgerType.Debit, Direction = LedgerDirection.AP, Amount = 5_000_000m, EntryDate = t.AddDays(-25), DueDate = t.AddDays(-10) }); // 0-30N AP

            var report = await svc.GetAgingReportAsync(t);
            Assert.Equal(1_000_000m, report.ArSummary.B0_30);
            Assert.Equal(2_000_000m, report.ArSummary.B31_60);
            Assert.Equal(3_000_000m, report.ArSummary.B61_90);
            Assert.Equal(40_000_000m, report.ArSummary.Over90);
            Assert.Equal(25_000_000m, report.ArSummary.Tt48ProvisionTotal); // 3M + 5M + 7M + 10M

            Assert.Equal(5_000_000m, report.ApSummary.B0_30);
            Assert.Equal(10_000_000m, report.ApSummary.B31_60);

            var detail = await svc.GetPartnerAgingDetailAsync(arPid, t);
            Assert.NotNull(detail);
            Assert.Equal(7, detail!.ArOpenItems.Count);
            Assert.Equal(25_000_000m, detail.Tt48ProvisionTotal);

            var agingXlsx = await exp.ExportAgingExcelAsync();
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, agingXlsx[..4]);
            var agingPdf = await exp.ExportAgingPdfAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(agingPdf, 0, 5));
        }
    }

    [Fact]
    public async Task ThreeWayMatching_HandlesExact_WithinTolerance_And_OutOfToleranceDiscrepancy()
    {
        var (db, svc, _, conn) = NewHarness();
        using (conn)
        {
            var t = DateTime.Today;
            var pid = await svc.CreatePartnerAsync(new Partner { Code = "SP-01", Name = "Shopee VN", PartnerType = "Marketplace" });

            await svc.CreateToleranceRuleAsync(new MatchingToleranceRule
            {
                Code = "TOL-TEST", Name = "Test Rule 5k", Scope = "All", Priority = 1,
                MaxAmountToleranceVnd = 5_000m, MaxPctTolerance = 0.1m, DateWindowDays = 5, IsActive = true
            });

            // 1. Exact 3-way match (50,000,000 == 50,000,000 == 50,000,000)
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = pid, DocNo = "ORD-EXACT", Type = LedgerType.Credit, Amount = 50_000_000m, EntryDate = t });
            await svc.CreatePlatformLineAsync(new PlatformCodLine { SourceType = "Marketplace", PlatformCode = "SHOPEE", OrderCode = "ORD-EXACT", PartnerId = pid, SettlementDate = t, GrossAmount = 52_000_000m, PlatformFee = 2_000_000m, NetPayoutAmount = 50_000_000m, BankRefNo = "BNK-EXACT" });
            await svc.CreateBankLineAsync(new BankStatementLine { BankCode = "VCB", BankRefNo = "BNK-EXACT", ParsedDocNo = "ORD-EXACT", PartnerId = pid, TransactionDate = t, Amount = 50_000_000m });

            // 2. Within tolerance (diff = 3,500 <= 5,000)
            await svc.AddEntryAsync(new LedgerEntry { PartnerId = pid, DocNo = "ORD-TOL", Type = LedgerType.Credit, Amount = 20_000_000m, EntryDate = t });
            await svc.CreatePlatformLineAsync(new PlatformCodLine { SourceType = "Marketplace", PlatformCode = "SHOPEE", OrderCode = "ORD-TOL", PartnerId = pid, SettlementDate = t, GrossAmount = 21_000_000m, PlatformFee = 1_000_000m, NetPayoutAmount = 20_000_000m, BankRefNo = "BNK-TOL" });
            await svc.CreateBankLineAsync(new BankStatementLine { BankCode = "VCB", BankRefNo = "BNK-TOL", ParsedDocNo = "ORD-TOL", PartnerId = pid, TransactionDate = t, Amount = 19_996_500m });

            // 3. Out of tolerance (diff = 2,500,000 > 5,000) -> Disputed + auto DisputeTicket
            await svc.CreatePlatformLineAsync(new PlatformCodLine { SourceType = "COD", PlatformCode = "GHTK", OrderCode = "ORD-DIFF", PartnerId = pid, SettlementDate = t, GrossAmount = 30_000_000m, PlatformFee = 1_000_000m, NetPayoutAmount = 29_000_000m, BankRefNo = "BNK-DIFF" });
            await svc.CreateBankLineAsync(new BankStatementLine { BankCode = "TCB", BankRefNo = "BNK-DIFF", ParsedDocNo = "ORD-DIFF", PartnerId = pid, TransactionDate = t, Amount = 26_500_000m });

            var res = await svc.RunThreeWayMatchAsync();
            Assert.Equal(1, res.MatchedExact);
            Assert.Equal(1, res.MatchedWithTolerance);
            Assert.Equal(1, res.DisputedCount);
            Assert.Equal(1, res.TicketsCreated);

            var disputes = await svc.DisputesAsync(DisputeStatus.Unmatched);
            Assert.Single(disputes);
            Assert.Equal(2_500_000m, disputes[0].DiscrepancyAmount);
            Assert.Equal("ORD-DIFF", disputes[0].RefDocNo);
        }
    }

    [Fact]
    public async Task DisputeTicketWorkflow_Transitions_And_WriteOffGlGuard()
    {
        var (db, svc, _, conn) = NewHarness();
        using (conn)
        {
            var (_, _, ticket) = await svc.CreateDisputeAsync(new DisputeTicket
            {
                Title = "Lệch phí hoàn Shopee",
                SourceChannel = "Shopee",
                RefDocNo = "SP-999",
                DiscrepancyAmount = 1_200_000m,
                ReasonCode = "FEE_DIFF"
            });
            Assert.NotNull(ticket);
            Assert.Equal(DisputeStatus.Unmatched, ticket!.Status);

            // Cannot jump directly Unmatched -> WriteOff
            var (okJump, _, _) = await svc.TransitionDisputeAsync(ticket.Id, DisputeStatus.WriteOff, "Thử nhảy cóc", "6425", "Tester");
            Assert.False(okJump);

            // Unmatched -> Investigating -> Disputed -> Resolved
            Assert.True((await svc.TransitionDisputeAsync(ticket.Id, DisputeStatus.Investigating, "Đang kiểm tra AWB", null, "KT1")).ok);
            Assert.True((await svc.TransitionDisputeAsync(ticket.Id, DisputeStatus.Disputed, "Đã gửi khiếu nại sàn", null, "KT1")).ok);
            var (okRes, _, resolved) = await svc.TransitionDisputeAsync(ticket.Id, DisputeStatus.Resolved, "Sàn đã hoàn tiền", null, "KTT");
            Assert.True(okRes);
            Assert.Equal(DisputeStatus.Resolved, resolved!.Status);
            Assert.NotNull(resolved.ResolvedAt);

            // Second ticket: Investigating -> WriteOff requires GL code
            var (_, _, t2) = await svc.CreateDisputeAsync(new DisputeTicket
            {
                Title = "Phí chuyển khoản lẻ",
                SourceChannel = "Bank",
                RefDocNo = "VCB-FEE-1",
                DiscrepancyAmount = 3_300m,
                ReasonCode = "BANK_FEE"
            });
            await svc.TransitionDisputeAsync(t2!.Id, DisputeStatus.Investigating, "Kiểm tra phí NH", null, "KT1");
            Assert.False((await svc.TransitionDisputeAsync(t2.Id, DisputeStatus.WriteOff, "Thiếu mã TK", "", "KTT")).ok);
            var (okWo, _, wo) = await svc.TransitionDisputeAsync(t2.Id, DisputeStatus.WriteOff, "Xóa lệch phí NH", "6425", "KTT");
            Assert.True(okWo);
            Assert.Equal(DisputeStatus.WriteOff, wo!.Status);
            Assert.Equal("6425", wo.WriteOffGlCode);
        }
    }

    [Fact]
    public async Task OrgCrud_Pagination_BiReport_And_Exports_WorkEndToEnd()
    {
        var (db, svc, exp, conn) = NewHarness();
        using (conn)
        {
            await Seeder.SeedAsync(db);

            // Org CRUD
            var (okOrg, _, org) = await svc.CreateOrgAsync(new Org { Code = "CN-CT", Name = "Chi nhánh Cần Thơ", TaxCode = "1800998877" });
            Assert.True(okOrg);
            Assert.NotNull(org);
            var (okUpd, _, updOrg) = await svc.UpdateOrgAsync(org!.Id, new Org { Code = "CN-CT", Name = "Chi nhánh Cần Thơ — Pro", IsActive = true });
            Assert.True(okUpd);
            Assert.Equal("Chi nhánh Cần Thơ — Pro", updOrg!.Name);
            Assert.False((await svc.DeleteOrgAsync(TenantContext.DefaultOrgId)).ok);
            Assert.True((await svc.DeleteOrgAsync(org.Id)).ok);

            // Pagination check (15/25/50)
            var items = Enumerable.Range(1, 32).ToList();
            var p1 = ReconService.Paginate(items, 1, 15);
            Assert.Equal(15, p1.Items.Count);
            Assert.Equal(32, p1.TotalCount);
            Assert.Equal(3, p1.TotalPages);
            var p25 = ReconService.Paginate(items, 2, 25);
            Assert.Equal(7, p25.Items.Count);
            Assert.Equal(2, p25.TotalPages);

            // BI Controller & Exports
            var ctrl = new ApiV1Controller(svc, new NullTestCache(), new TenantContext { OrgId = TenantContext.DefaultOrgId });
            var biRes = Assert.IsType<OkObjectResult>(await ctrl.ReconBi());
            Assert.NotNull(biRes.Value);

            var biXlsx = await exp.ExportBiExcelAsync();
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, biXlsx[..4]);
            using (var wb = new XLWorkbook(new MemoryStream(biXlsx)))
            {
                Assert.True(wb.Worksheets.Contains("TongHop_BI_3Chieu"));
                Assert.True(wb.Worksheets.Contains("TranhChap_SLA"));
                Assert.True(wb.Worksheets.Contains("RuiRo_TuoiNo_TT48"));
            }

            var biPdf = await exp.ExportBiPdfAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(biPdf, 0, 5));
        }
    }

    private sealed class NullTestCache : ICache
    {
        public bool Enabled => false;
        public Task<T?> GetAsync<T>(string key) => Task.FromResult<T?>(default);
        public Task SetAsync<T>(string key, T value, TimeSpan ttl) => Task.CompletedTask;
        public Task RemoveByPrefixAsync(string prefix) => Task.CompletedTask;
    }
}
