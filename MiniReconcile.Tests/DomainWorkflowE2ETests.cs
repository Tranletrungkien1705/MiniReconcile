using System.Reflection;
using System.Text;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Controllers;
using MiniReconcile.Data;
using MiniReconcile.Models;
using MiniReconcile.Services;
using Xunit;

namespace MiniReconcile.Tests;

public class DomainWorkflowE2ETests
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
    public void Controllers_With_Mutating_Routes_Have_Explicit_Authorize_Attribute()
    {
        Assert.NotNull(typeof(ApiV1Controller).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(typeof(ExportController).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Fact]
    public async Task EndToEnd_ImportBankAndCod_AutoMatch_ManualExceptionResolve_PeriodLock_And_Export()
    {
        var (db, baseSvc, w23, exp, conn) = await NewHarnessAsync();
        using (conn)
        {
            var today = DateTime.Today;
            var todayStr = today.ToString("yyyy-MM-dd");
            var pid = await baseSvc.CreatePartnerAsync(new Partner
            {
                Code = "E2E-COD-01",
                Name = "Đối tác Giao hàng E2E",
                PartnerType = "Carrier",
                Direction = LedgerDirection.AR,
                PaymentTermDays = 15,
                CreditLimit = 500_000_000m
            });

            // 1. Ledger invoices for exact auto-match, tolerance match, out-of-tolerance mismatch & manual match
            await baseSvc.AddEntryAsync(new LedgerEntry
            {
                PartnerId = pid, DocNo = "E2E-EXACT-01", Type = LedgerType.Credit,
                Amount = 12_000_000m, EntryDate = today, ChannelCode = "GHN"
            });
            await baseSvc.AddEntryAsync(new LedgerEntry
            {
                PartnerId = pid, DocNo = "E2E-EXCEP-02", Type = LedgerType.Credit,
                Amount = 20_000_000m, EntryDate = today, ChannelCode = "GHN"
            });
            await baseSvc.AddEntryAsync(new LedgerEntry
            {
                PartnerId = pid, DocNo = "E2E-MAN-03", Type = LedgerType.Credit,
                Amount = 8_500_000m, EntryDate = today, ChannelCode = "VCB"
            });

            // 2. Bank & COD Statement Import (CSV) + SHA-256 dedup check
            var bankCsv = string.Join("\n",
            [
                $"{todayStr},BNK-E2E-01,12000000,THANH TOAN E2E-EXACT-01,E2E-EXACT-01,E2E-COD-01",
                $"{todayStr},BNK-E2E-02,18500000,THANH TOAN E2E-EXCEP-02,E2E-EXCEP-02,E2E-COD-01",
                $"{todayStr},BNK-E2E-03,8500000,CHUYEN KHOAN THU CONG KHAC MA,REF-MANUAL-03,E2E-COD-01"
            ]);
            var bankImp = await w23.ImportStatementsAsync(
                new StatementImportReq("Bank", "VCB", "e2e_bank.csv", bankCsv, null, "e2e_ops", pid));
            Assert.Equal(3, bankImp.ImportedCount);
            Assert.Equal(0, bankImp.DuplicateCount);

            var codCsv = string.Join("\n",
            [
                $"{todayStr},E2E-EXACT-01,12500000,500000,0,12000000,BNK-E2E-01,E2E-COD-01",
                $"{todayStr},E2E-EXCEP-02,20500000,500000,0,20000000,BNK-E2E-02,E2E-COD-01"
            ]);
            var codImp = await w23.ImportStatementsAsync(
                new StatementImportReq("COD", "GHN", "e2e_cod.csv", codCsv, null, "e2e_ops", pid));
            Assert.Equal(2, codImp.ImportedCount);
            Assert.Equal(0, codImp.DuplicateCount);

            // Re-import must be deduped by SHA-256
            var codDup = await w23.ImportStatementsAsync(
                new StatementImportReq("COD", "GHN", "e2e_cod.csv", codCsv, null, "e2e_ops", pid));
            Assert.Equal(0, codDup.ImportedCount);
            Assert.Equal(2, codDup.DuplicateCount);

            // 3. Auto-Match (3-way) -> E2E-EXACT-01 AutoMatched, E2E-EXCEP-02 Disputed + Ticket created
            var matchRes = await w23.RunSmartThreeWayMatchAsync();
            Assert.True(matchRes.MatchedExact >= 1);
            Assert.True(matchRes.DisputedCount >= 1);

            var exactPlat = await db.PlatformCodLines.AsNoTracking()
                .FirstAsync(p => p.OrderCode == "E2E-EXACT-01");
            Assert.Equal(ThreeWayMatchStatus.AutoMatched, exactPlat.MatchStatus);

            var excepTicket = await db.DisputeTickets
                .FirstOrDefaultAsync(t => t.RefDocNo == "E2E-EXCEP-02");
            Assert.NotNull(excepTicket);
            Assert.Equal(DisputeStatus.Unmatched, excepTicket!.Status);

            // 4. Manual Exception Resolve:
            // (a) Manual 3-way match for E2E-MAN-03 (different RefDocNo from Bank description)
            var manBank = await db.BankStatementLines.AsNoTracking()
                .FirstAsync(b => b.BankRefNo == "BNK-E2E-03");
            var manLedger = await db.Ledger.AsNoTracking()
                .FirstAsync(l => l.DocNo == "E2E-MAN-03");
            var (okMan, _, manGroup) = await baseSvc.ManualMatchAsync(
                manBank.Id, null, manLedger.Id, "Khớp thủ công chứng từ khác mã");
            Assert.True(okMan);
            Assert.False(string.IsNullOrWhiteSpace(manGroup));

            // (b) Dispute ticket transition -> Maker propose Write-Off -> Checker approve Write-Off
            var (okTrans, _, _) = await baseSvc.TransitionDisputeAsync(
                excepTicket.Id, DisputeStatus.Investigating, "Xác minh chênh lệch COD", null, "maker_e2e");
            Assert.True(okTrans);

            var (okProp, _, _) = await w23.ProposeWriteOffAsync(
                excepTicket.Id, "6425", 1_500_000m, "Phí bồi hoàn COD đã duyệt", "maker_e2e");
            Assert.True(okProp);

            // Maker cannot approve own write-off
            Assert.False((await w23.ApproveWriteOffAsync(excepTicket.Id, "maker_e2e", "Self-approve")).ok);

            var (okAppr, _, closedTicket) = await w23.ApproveWriteOffAsync(
                excepTicket.Id, "checker_e2e", "Kế toán trưởng duyệt xử lý ngoại lệ");
            Assert.True(okAppr);
            Assert.Equal(DisputeStatus.WriteOff, closedTicket!.Status);
            Assert.NotNull(closedTicket.AdjustmentEntryId);

            // 5. Statement Lock & Fiscal Period Lock
            var (okStmt, _, stmtId) = await baseSvc.CreateStatementAsync(pid, today.AddDays(-1), today.AddDays(1));
            Assert.True(okStmt);
            Assert.True((await baseSvc.SetStatusAsync(stmtId, StatementStatus.Sent, null)).ok);
            Assert.True((await baseSvc.SetStatusAsync(stmtId, StatementStatus.Confirmed, null)).ok);
            Assert.True((await baseSvc.SetStatusAsync(stmtId, StatementStatus.Closed, null)).ok);

            var lockedStmt = await baseSvc.GetStatementAsync(stmtId);
            Assert.Equal(StatementStatus.Closed, lockedStmt!.Status);

            var periodCode = $"E2E-{today:yyyyMM}";
            var (okPer, _, period) = await w23.SaveFiscalPeriodAsync(new FiscalPeriod
            {
                PeriodCode = periodCode,
                FiscalYear = today.Year,
                FromDate = today.AddDays(-5),
                ToDate = today.AddDays(5),
                Status = "Open"
            });
            Assert.True(okPer);

            var (okHard, _, hardPeriod) = await w23.CloseFiscalPeriodAsync(
                period!.Id, "HardClosed", "chief_e2e", "Khóa sổ đối soát E2E");
            Assert.True(okHard);
            Assert.Equal("HardClosed", hardPeriod!.Status);

            // Reversing an entry frozen inside a Closed statement must be blocked
            var (okRevStmt, revStmtMsg, _) = await w23.ReverseLedgerEntryAsync(
                closedTicket.AdjustmentEntryId!.Value, "chief_e2e", "Thử đảo sau chốt bảng đối soát");
            Assert.False(okRevStmt);
            Assert.Contains("đã chốt", revStmtMsg);

            // Reversing an un-statemented entry inside a HardClosed fiscal period must be blocked
            var unStmtEntry = new LedgerEntry
            {
                PartnerId = pid, DocNo = "E2E-LOCK-04", Type = LedgerType.Debit,
                Amount = 1_000_000m, EntryDate = today, ChannelCode = "VCB"
            };
            await baseSvc.AddEntryAsync(unStmtEntry);
            var (okRevPeriod, revPeriodMsg, _) = await w23.ReverseLedgerEntryAsync(
                unStmtEntry.Id, "chief_e2e", "Thử đảo sau khóa sổ kỳ kế toán");
            Assert.False(okRevPeriod);
            Assert.Contains("HardClosed", revPeriodMsg);

            // Re-opening a HardClosed period without reason must be rejected
            Assert.False((await w23.CloseFiscalPeriodAsync(period.Id, "Open", "chief_e2e", "")).ok);

            // 6. Export Excel (.xlsx) & PDF (.pdf)
            var xlsxBytes = await exp.ExportExcelAsync();
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, xlsxBytes[..4]);
            using (var wb = new XLWorkbook(new MemoryStream(xlsxBytes)))
            {
                Assert.True(wb.Worksheets.Count >= 1);
            }

            var pdfBytes = await exp.ExportPdfAsync(stmtId, pid);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

            var letterPdf = await exp.ExportConfirmationLetterPdfAsync(pid, stmtId);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(letterPdf, 0, 5));
        }
    }
}
