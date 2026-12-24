using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Models;
using MiniReconcile.Services;
using Xunit;

namespace MiniReconcile.Tests;

public class BugFixes1224Tests
{
    private static async Task<(AppDbContext db, ReconService svc, Wave23ReconService w23)> SeededAsync(SqliteConnection conn)
    {
        conn.Open();
        var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options, new TenantContext { OrgId = TenantContext.DefaultOrgId });
        await Seeder.SeedAsync(db);
        var svc = new ReconService(db);
        return (db, svc, new Wave23ReconService(db, svc));
    }

    [Fact]
    public async Task OrgId_LayTuPhien_KhongNhanTuNguoiGoi()
    {
        using var conn = new SqliteConnection("DataSource=:memory:"); var (db, _, _) = await SeededAsync(conn);
        var other = Guid.NewGuid();
        var p = new Partner { Code = "ORG-T", Name = "X", OrgId = other };
        db.Partners.Add(p); await db.SaveChangesAsync();
        Assert.Equal(TenantContext.DefaultOrgId, p.OrgId);
        p.OrgId = other; p.Name = "Y"; await db.SaveChangesAsync();
        Assert.Equal((TenantContext.DefaultOrgId, "Y"), (p.OrgId, p.Name));
    }

    [Fact]
    public async Task CapLaiLinkDoiTac_ThuHoiLinkCu()
    {
        using var conn = new SqliteConnection("DataSource=:memory:"); var (db, _, w23) = await SeededAsync(conn);
        var id = await db.Statements.Select(s => s.Id).FirstAsync();
        var a = (await w23.IssuePortalTokenAsync(id, "t")).token!;
        var b = (await w23.IssuePortalTokenAsync(id, "t")).token!;
        Assert.False((await w23.RespondPortalStatementAsync(a.Token, a.OtpCode, true, null, null)).ok);
        Assert.Equal(b.Token, (await db.PartnerPortalTokens.SingleAsync(t => t.StatementId == id && t.Status == "Active")).Token);
    }

    [Fact]
    public async Task TepDoiTac_LuuOMayChu_ChanDuongDanLa()
    {
        using var conn = new SqliteConnection("DataSource=:memory:"); var (db, svc, _) = await SeededAsync(conn);
        var id = await db.Partners.Select(p => p.Id).FirstAsync();
        Assert.True((await svc.SetPartnerMediaAsync(id, "data:image/png;base64,AA==", null, null)).ok);
        Assert.False((await svc.SetPartnerMediaAsync(id, null, null, "javascript:alert(1)")).ok);
        Assert.StartsWith("data:image/", (await db.Partners.AsNoTracking().SingleAsync(p => p.Id == id)).ImageUrl);
    }
}
