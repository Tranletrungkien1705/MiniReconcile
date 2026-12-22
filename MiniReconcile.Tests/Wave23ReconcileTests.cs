using System.Text;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Models;
using MiniReconcile.Services;
using Xunit;

namespace MiniReconcile.Tests;

public class Wave23ReconcileTests
{
    private static async Task<(AppDbContext db, ReconService baseSvc, Wave23ReconService w23, ReconExportService exp, SqliteConnection conn)> NewHarnessAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var tenant = new TenantContext { OrgId = TenantContext.DefaultOrgId };
        var db = new AppDbContext(opt, tenant);
        await Seeder.SeedAsync(db);
        var baseSvc = new ReconService(db);
        var w23 = new Wave23ReconService(db, baseSvc);
        var exp = new ReconExportService(db, baseSvc, tenant, w23);
        return (db, baseSvc, w23, exp, conn);
    }

    [Fact]
    public async Task MultiSourceImporter_DedupesSha256_AndDetectsMarketplaceFeeLeakage()
    {
        var (_, _, w23, _, conn) = await NewHarnessAsync();
        using (conn)
        {
            var t = DateTime.Today.ToString("yyyy-MM-dd");
            // Shopee configured fee sum is 4.0 + 2.95 + 2.0 = 8.95% -> 8.95M on 100M GMV; charge 12M => leakage > 3M
            var mktCsv = $"{t},SP-TEST-8801,100000000,12000000,1500000,86500000,VCB-SP-8801,DT-SHOPEE";
            var res1 = await w23.ImportStatementsAsync(new StatementImportReq("Marketplace", "SHOPEE", "shopee_test.csv", mktCsv, null, "recon_ops"));
            Assert.Equal(1, res1.ImportedCount);
            Assert.Equal(0, res1.DuplicateCount);
            Assert.Equal(1, res1.AnomalyCount);
            Assert.NotEmpty(res1.Alerts);

            // Re-importing same rows should dedupe via SHA-256
            var res2 = await w23.ImportStatementsAsync(new StatementImportReq("Marketplace", "SHOPEE", "shopee_test.csv", mktCsv, null, "recon_ops"));
            Assert.Equal(0, res2.ImportedCount);
            Assert.Equal(1, res2.DuplicateCount);

            var batches = await w23.GetImportBatchesAsync(null, null, 1, 15);
            Assert.True(batches.TotalCount >= 5);
        }
    }

    [Fact]
    public async Task ToleranceRuleDryRun_PreviewsWithoutMutating_AndSmartMultiMatchGroupsInstallments()
    {
        var (db, baseSvc, w23, _, conn) = await NewHarnessAsync();
        using (conn)
        {
            var t = DateTime.Today;
            var pid = await baseSvc.CreatePartnerAsync(new Partner { Code = "MP-01", Name = "Sàn Multi Test", PartnerType = "Marketplace" });

            await baseSvc.CreatePlatformLineAsync(new PlatformCodLine
            {
                SourceType = "Marketplace", PlatformCode = "TIKTOK", OrderCode = "TT-SPLIT-01",
                PartnerId = pid, OrderDate = t, SettlementDate = t,
                GrossAmount = 54_000_000m, PlatformFee = 4_000_000m, NetPayoutAmount = 50_000_000m, BankRefNo = "BNK-SPLIT-01"
            });
            await baseSvc.CreateBankLineAsync(new BankStatementLine
            {
                BankCode = "VCB", BankRefNo = "BNK-SPLIT-01", ParsedDocNo = "TT-SPLIT-01",
                PartnerId = pid, TransactionDate = t, Amount = 25_000_000m, Description = "Dot 1"
            });
            await baseSvc.CreateBankLineAsync(new BankStatementLine
            {
                BankCode = "VCB", BankRefNo = "BNK-SPLIT-01", ParsedDocNo = "TT-SPLIT-01",
                PartnerId = pid, TransactionDate = t, Amount = 25_000_000m, Description = "Dot 2"
            });

            var rule = await db.MatchingToleranceRules.FirstAsync();
            var unmatchedBefore = await db.BankStatementLines.CountAsync(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched);

            var dry = await w23.DryRunRuleAsync(rule.Id);
            Assert.True(dry.CandidateCount > 0);
            Assert.Equal(unmatchedBefore, await db.BankStatementLines.CountAsync(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched));

            var smart = await w23.RunSmartThreeWayMatchAsync();
            Assert.True(smart.MatchedExact >= 1);
            var matchedPlat = await db.PlatformCodLines.FirstAsync(p => p.OrderCode == "TT-SPLIT-01");
            Assert.Equal(ThreeWayMatchStatus.AutoMatched, matchedPlat.MatchStatus);
        }
    }

    [Fact]
    public async Task WriteOffMakerChecker_EnforcesSeparation_And_LedgerReversal_CreditCheck_Work()
    {
        var (db, baseSvc, w23, _, conn) = await NewHarnessAsync();
        using (conn)
        {
            var (_, _, ticket) = await baseSvc.CreateDisputeAsync(new DisputeTicket
            {
                Title = "Lệch phí test Maker-Checker",
                SourceChannel = "Bank",
                RefDocNo = "VCB-999",
                PartnerId = (await db.Partners.FirstAsync()).Id,
                DiscrepancyAmount = 45_000m,
                ReasonCode = "BANK_FEE"
            });
            await baseSvc.TransitionDisputeAsync(ticket!.Id, DisputeStatus.Investigating, "Đang rà soát", null, "maker_a");

            var (okProp, _, proposed) = await w23.ProposeWriteOffAsync(ticket.Id, "6425", 45_000m, "Phí chuyển khoản", "maker_a");
            Assert.True(okProp);
            Assert.Equal("PendingChecker", proposed!.ApprovalStatus);

            // Same Maker trying to approve must be rejected
            var (okSame, msgSame, _) = await w23.ApproveWriteOffAsync(ticket.Id, "maker_a", "Tự duyệt");
            Assert.False(okSame);
            Assert.Contains("Maker", msgSame);

            // Distinct Checker approves & creates adjustment ledger entry
            var (okDiff, _, approved) = await w23.ApproveWriteOffAsync(ticket.Id, "checker_b", "Duyệt hợp lệ");
            Assert.True(okDiff);
            Assert.Equal("Approved", approved!.ApprovalStatus);
            Assert.Equal(DisputeStatus.WriteOff, approved.Status);
            Assert.NotNull(approved.AdjustmentEntryId);

            // Reverse adjustment entry (immutable reversal)
            var (okRev, _, revEntry) = await w23.ReverseLedgerEntryAsync(approved.AdjustmentEntryId!.Value, "chief_acc", "Kiểm thử đảo bút toán");
            Assert.True(okRev);
            Assert.True(revEntry!.IsReversal);
            Assert.False((await w23.ReverseLedgerEntryAsync(approved.AdjustmentEntryId!.Value, "chief_acc", "Đảo lần 2")).ok);

            // Credit Check on seeded CreditHold partner DL-HYD-GP
            var holdCheck = await w23.CheckPartnerCreditAsync("DL-HYD-GP", 50_000_000m);
            Assert.NotNull(holdCheck);
            Assert.False(holdCheck!.Approved);
        }
    }

    [Fact]
    public async Task PortalDetail_DoesNotExposeOtp_And_LocksAfterFiveWrongAttempts()
    {
        Assert.DoesNotContain(typeof(PortalWorkspaceDetailDto).GetProperties(), p => p.Name.Contains("Otp"));

        var (db, _, w23, _, conn) = await NewHarnessAsync();
        using (conn)
        {
            var stmt = await db.Statements.FirstAsync(s => s.Status == StatementStatus.Sent);
            var (_, _, tok) = await w23.IssuePortalTokenAsync(stmt.Id, "recon_ops");
            for (var i = 0; i < 5; i++)
                Assert.False((await w23.RespondPortalStatementAsync(tok!.Token, "000000", true, null, null)).ok);

            Assert.False((await w23.RespondPortalStatementAsync(tok!.Token, tok.OtpCode, true, null, null)).ok);
        }
    }

    [Fact]
    public async Task ZeroLoginPortalOtp_NettingMakerChecker_DsoLeakageBi_And_Exports_Work()
    {
        var (db, _, w23, exp, conn) = await NewHarnessAsync();
        using (conn)
        {
            var sentStmt = await db.Statements.FirstAsync(s => s.Status == StatementStatus.Sent);
            var (okTok, _, tok) = await w23.IssuePortalTokenAsync(sentStmt.Id, "recon_ops");
            Assert.True(okTok);
            Assert.NotNull(tok);

            var view = await w23.GetPortalStatementAsync(tok!.Token);
            Assert.NotNull(view);
            Assert.NotEmpty(view!.Lines);

            // Wrong OTP rejected
            Assert.False((await w23.RespondPortalStatementAsync(tok.Token, "000000", true, null, "127.0.0.1")).ok);

            // Valid OTP confirms statement
            var (okConf, _, confirmedView) = await w23.RespondPortalStatementAsync(tok.Token, tok.OtpCode, true, null, "127.0.0.1");
            Assert.True(okConf);
            Assert.Equal("Confirmed", confirmedView!.TokenStatus);

            // Netting Batch Maker != Checker
            var ghtk = await db.Partners.FirstAsync(p => p.Code == "VC-GHTK");
            var (okNet, _, nb) = await w23.CreateNettingBatchAsync(ghtk.Id, 5_000_000m, "maker_arap", "Cấn trừ COD");
            Assert.True(okNet);
            Assert.False((await w23.ApproveNettingBatchAsync(nb!.Id, "maker_arap")).ok);
            Assert.True((await w23.ApproveNettingBatchAsync(nb.Id, "checker_chief")).ok);

            // DSO & Leakage BI
            var bi = await w23.GetDsoLeakageBiAsync();
            Assert.NotEmpty(bi.MarketplaceWaterfall);
            Assert.NotEmpty(bi.CodAudit);
            Assert.Equal(3, bi.CashForecast90Days.Count);

            // PDF & Excel exports
            var letterPdf = await exp.ExportConfirmationLetterPdfAsync(statementId: sentStmt.Id);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(letterPdf, 0, 5));

            var leakXlsx = await exp.ExportLeakageBiExcelAsync();
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, leakXlsx[..4]);
            using (var wb = new XLWorkbook(new MemoryStream(leakXlsx)))
            {
                Assert.True(wb.Worksheets.Contains("DSO_CEI_STP"));
                Assert.True(wb.Worksheets.Contains("Marketplace_Waterfall"));
                Assert.True(wb.Worksheets.Contains("COD_3PL_Audit"));
            }

            var leakPdf = await exp.ExportLeakageBiPdfAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(leakPdf, 0, 5));
        }
    }

    [Fact]
    public async Task ImportBatchDetail_And_NettingBatchDetail_ReturnFullWorkspaceData()
    {
        var (db, _, w23, _, conn) = await NewHarnessAsync();
        using (conn)
        {
            // 1. Seeded import batch detail (fallback linking to channel lines)
            var seededImp = await db.ImportBatches.FirstAsync();
            var seededDetail = await w23.GetImportBatchDetailAsync(seededImp.Id);
            Assert.NotNull(seededDetail);
            Assert.Equal(seededImp.BatchNo, seededDetail!.Batch.BatchNo);
            Assert.True(seededDetail.MatchStats.TotalLines > 0);

            // 2. Freshly imported batch detail (direct ImportBatchId linking + audit logs)
            var t = DateTime.Today.ToString("yyyy-MM-dd");
            var bankCsv = $"{t},VCB-DET-01,25000000,KHACH THANH TOAN HD-DET-01,HD-DET-01,DL-HYD-GP";
            var impRes = await w23.ImportStatementsAsync(new StatementImportReq("Bank", "VCB", "vcb_detail.csv", bankCsv, null, "recon_ops"));
            var freshDetail = await w23.GetImportBatchDetailAsync(impRes.Batch.Id);
            Assert.NotNull(freshDetail);
            Assert.Equal("Bank", freshDetail!.LineKind);
            Assert.False(freshDetail.LinkedByChannelFallback);
            Assert.Single(freshDetail.BankLines);
            Assert.Equal(25_000_000m, freshDetail.MatchStats.TotalNet);
            Assert.NotEmpty(freshDetail.AuditLogs);
            Assert.Null(await w23.GetImportBatchDetailAsync(999999));

            // 3. Netting batch detail (Draft -> projected impact, Approved -> posted ledger entries)
            var ghtk = await db.Partners.FirstAsync(p => p.Code == "VC-GHTK");
            var (okNet, _, nb) = await w23.CreateNettingBatchAsync(ghtk.Id, 6_000_000m, "maker_det", "Chi tiết bù trừ COD");
            Assert.True(okNet);
            var draftDetail = await w23.GetNettingBatchDetailAsync(nb!.Id);
            Assert.NotNull(draftDetail);
            Assert.NotNull(draftDetail!.Partner);
            Assert.Equal("VC-GHTK", draftDetail.Partner!.Code);
            Assert.Equal(2, draftDetail.LedgerImpact.Count);
            Assert.All(draftDetail.LedgerImpact, r => Assert.Null(r.Id));
            Assert.NotEmpty(draftDetail.AuditLogs);

            var (okApp, _, _) = await w23.ApproveNettingBatchAsync(nb.Id, "checker_det");
            Assert.True(okApp);
            var approvedDetail = await w23.GetNettingBatchDetailAsync(nb.Id);
            Assert.NotNull(approvedDetail);
            Assert.Equal("Approved", approvedDetail!.Batch.Status);
            Assert.Equal(2, approvedDetail.LedgerImpact.Count);
            Assert.All(approvedDetail.LedgerImpact, r => Assert.NotNull(r.Id));
            Assert.Null(await w23.GetNettingBatchDetailAsync(999999));
        }
    }
}
