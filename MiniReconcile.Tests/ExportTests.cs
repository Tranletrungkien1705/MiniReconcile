using System.Text;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Services;
using Xunit;

namespace MiniReconcile.Tests;

public class ExportTests
{
    private static async Task<(AppDbContext db, IReconExportService svc, SqliteConnection conn)> NewExportSvcAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var tenant = new TenantContext { OrgId = TenantContext.DefaultOrgId };
        var db = new AppDbContext(opt, tenant);
        await Seeder.SeedAsync(db);
        var reconSvc = new ReconService(db);
        return (db, new ReconExportService(db, reconSvc, tenant), conn);
    }

    [Fact]
    public async Task ExportExcel_ReturnsValidXlsxWithReconcileSheets()
    {
        var (db, svc, conn) = await NewExportSvcAsync();
        using (conn)
        await using (db)
        {
            var bytes = await svc.ExportExcelAsync();
            Assert.True(bytes.Length > 100);
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, bytes[..4]);

            using var wb = new XLWorkbook(new MemoryStream(bytes));
            Assert.True(wb.Worksheets.Contains("Sao kê ngân hàng"));
            Assert.True(wb.Worksheets.Contains("Đối soát công nợ"));
            Assert.True(wb.Worksheets.Contains("Bảng đối soát"));
            Assert.True(wb.Worksheets.Contains("Lệch cần xử lý"));
        }
    }

    [Fact]
    public async Task ExportPdf_ReturnsValidPdfHeaderForSummaryAndStatement()
    {
        var (db, svc, conn) = await NewExportSvcAsync();
        using (conn)
        await using (db)
        {
            var summaryBytes = await svc.ExportPdfAsync();
            Assert.True(summaryBytes.Length > 500);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(summaryBytes, 0, 5));

            var stmt = await db.Statements.FirstAsync();
            var stmtBytes = await svc.ExportPdfAsync(statementId: stmt.Id);
            Assert.True(stmtBytes.Length > 500);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(stmtBytes, 0, 5));
        }
    }
}
