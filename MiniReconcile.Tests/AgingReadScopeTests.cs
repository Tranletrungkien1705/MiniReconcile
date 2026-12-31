using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniReconcile.Controllers;
using MiniReconcile.Data;
using MiniReconcile.Models;
using MiniReconcile.Services;
using Xunit;

namespace MiniReconcile.Tests;

public class AgingReadScopeTests
{
    private static readonly Guid A = Guid.Parse("10000000-0000-4000-8000-000000000001");
    private static readonly Guid B = Guid.Parse("10000000-0000-4000-8000-000000000002");
    private static readonly Guid Inactive = Guid.Parse("10000000-0000-4000-8000-000000000003");
    private static readonly Guid Absent = Guid.Parse("10000000-0000-4000-8000-000000000004");
    private const string Actor = "SYN-STAFF-ALPHA";
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static string ActorDigest(Guid org, string actor = Actor) => Hash($"MiniReconcile.AgingView.v1\n{org:D}\n{actor}");
    private static string PartnerDigest(Guid org, int id, string code) => Hash($"MiniReconcile.AgingPartner.v1\n{org:D}\n{id.ToString(CultureInfo.InvariantCulture)}\n{code}");
    private static string Day(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static JsonElement Json(object? value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    private static JsonElement Ok(IActionResult r) => Json(Assert.IsType<OkObjectResult>(r).Value);
    private static ClaimsPrincipal Principal(params string[] ids) =>
        new(new ClaimsIdentity(ids.Select((id,i) => new Claim(i==0?ClaimTypes.NameIdentifier:"sub",id))
            .Append(new Claim(ClaimTypes.Role,"accountant")), "synthetic"));

    private sealed class Fixture : IDisposable
    {
        private readonly SqliteConnection conn = new("DataSource=:memory:");
        private readonly ServiceProvider provider;
        public AppDbContext Db { get; }
        public TenantContext Tenant { get; }
        public ReconService Engine { get; }
        public ApiV1Controller Controller { get; }
        public int AlphaId { get; }
        public int ForeignId { get; }

        public Fixture(Guid? org = null)
        {
            conn.Open();
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
            using (var seed = new AppDbContext(options, new TenantContext { OrgId=A }))
            {
                seed.Database.EnsureCreated();
                seed.Orgs.AddRange(new Org { Id=A, Code="SYN-A", Name="SYN A", ApiKey="SYN-KEY-A" },
                    new Org { Id=B, Code="SYN-B", Name="SYN B", ApiKey="SYN-KEY-B" },
                    new Org { Id=Inactive, Code="SYN-C", Name="SYN C", ApiKey="SYN-KEY-C", IsActive=false });
                var alpha = new Partner { Code="ALPHA", Name="SYN Alpha", OpeningBalance=12.34m, OpeningApBalance=10.20m, Direction=LedgerDirection.Both };
                seed.Partners.AddRange(alpha,new Partner { Code="BETA", Name="SYN Beta", OpeningBalance=98.76m },
                    new Partner { Code="PAY", Name="SYN Pay", OpeningApBalance=44.44m, Direction=LedgerDirection.AP });
                seed.SaveChanges();
                AlphaId=alpha.Id;
                seed.Ledger.Add(new LedgerEntry { PartnerId=AlphaId, DocNo="SYN-DOC", EntryDate=DateTime.Today.AddDays(-60),
                    DueDate=DateTime.Today.AddDays(-31), Type=LedgerType.Debit, Direction=LedgerDirection.AR, Amount=100.12m,
                    Note="SYN-HIDDEN-NOTE", ChannelCode="SYN-HIDDEN-CHANNEL" });
                seed.SaveChanges();
            }
            using (var seedB = new AppDbContext(options,new TenantContext {OrgId=B}))
            {
                var foreign=new Partner{Code="ALPHA",Name="SYN Foreign",OpeningBalance=777777m};
                seedB.Partners.Add(foreign); seedB.SaveChanges(); ForeignId=foreign.Id;
            }
            using (var cmd=conn.CreateCommand()){cmd.CommandText="PRAGMA query_only=ON";cmd.ExecuteNonQuery();}
            Tenant = new TenantContext { OrgId=org??A };
            Db=new AppDbContext(options,Tenant);
            Engine=new ReconService(Db);
            provider=new ServiceCollection().AddSingleton(Db).BuildServiceProvider();
            Controller=new ApiV1Controller(Engine,null!,Tenant)
            {
                ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext {RequestServices=provider,User=Principal(Actor,Actor)}}
            };
            Headers(Tenant.OrgId);
        }
        public void Headers(Guid expectedOrg, string actor=Actor)
        {
            Controller.Request.Headers["X-Reconcile-Aging-Org"]=expectedOrg.ToString("D");
            Controller.Request.Headers["X-Reconcile-Aging-Actor"]=ActorDigest(expectedOrg,actor);
        }
        public Task<IActionResult> List(string? type="AR",string? q=null,int? page=1,int? pageSize=15,DateTime? asOf=null,bool opted=true,
            IEnumerable<KeyValuePair<string,string?>>? extra=null)
        {
            var values=new Dictionary<string,string?> {["agingView"]=opted?"true":"false"};
            if(type is not null) values["type"]=type;
            if(q is not null) values["q"]=q;
            if(page is not null) values["page"]=page.Value.ToString(CultureInfo.InvariantCulture);
            if(pageSize is not null) values["pageSize"]=pageSize.Value.ToString(CultureInfo.InvariantCulture);
            if(asOf is not null) values["asOf"]=Day(asOf.Value);
            Controller.Request.QueryString=QueryString.Create(values.Concat(extra??Array.Empty<KeyValuePair<string,string?>>()));
            return Controller.Aging(type,q,asOf,page,pageSize,opted);
        }
        public Task<IActionResult> Detail(int id,string code,DateTime? day=null,bool opted=true)
        {
            var date=day??DateTime.Today;
            Controller.Request.QueryString=QueryString.Create(new Dictionary<string,string?>{["agingView"]=opted?"true":"false",["asOf"]=Day(date)});
            Controller.Request.Headers["X-Reconcile-Aging-Partner"]=PartnerDigest(Tenant.OrgId,id,code);
            return Controller.PartnerAgingDetail(id,date,opted);
        }
        public void AssertReadOnly()
        {
            using var cmd=conn.CreateCommand();cmd.CommandText="PRAGMA query_only";Assert.Equal(1L,Convert.ToInt64(cmd.ExecuteScalar(),CultureInfo.InvariantCulture));
            Assert.Equal(4,Db.Partners.IgnoreQueryFilters().Count());
            Assert.Equal(1,Db.Ledger.IgnoreQueryFilters().Count());
            Assert.False(Db.ChangeTracker.HasChanges());
            Assert.Empty(Db.AuditLogs.IgnoreQueryFilters());
        }
        public void Dispose(){provider.Dispose();Db.Dispose();conn.Dispose();}
    }

    [Theory]
    [InlineData("AR")]
    [InlineData("AP")]
    public async Task ExactViewUsesNativeAmountsDirectionAndWholeOrgSummary(string type)
    {
        using var f=new Fixture();
        var native=await f.Engine.GetAgingReportAsync();
        var result=Ok(await f.List(type));
        var v=result.GetProperty("view");var report=result.GetProperty("report");
        Assert.Equal("aging-list-v1",v.GetProperty("kind").GetString());
        Assert.Equal(A,v.GetProperty("orgId").GetGuid());
        Assert.Equal(ActorDigest(A),v.GetProperty("actorDigest").GetString());
        Assert.Equal(type,v.GetProperty("type").GetString());
        Assert.Equal("",v.GetProperty("q").GetString());
        Assert.Equal(Day(native.AsOf),v.GetProperty("classificationDate").GetString());
        Assert.Equal(native.ArSummary,JsonSerializer.Deserialize<AgingSummaryDto>(report.GetProperty("arSummary"),new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.Equal(native.ApSummary,JsonSerializer.Deserialize<AgingSummaryDto>(report.GetProperty("apSummary"),new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.Equal(Json(native.Tt48Tiers).GetRawText(),report.GetProperty("tt48Tiers").GetRawText());
        var rows=report.GetProperty("paged").GetProperty("items");
        Assert.All(rows.EnumerateArray(),row=>Assert.Equal(type,row.GetProperty("direction").GetString()));
        Assert.DoesNotContain("SYN Foreign",rows.GetRawText());
        Assert.Equal("private, no-store",f.Controller.Response.Headers["Cache-Control"].ToString());
        f.AssertReadOnly();
    }

    [Fact]
    public async Task FilterOnlyListAndNativePageClampAndVerifiedEmpty()
    {
        using var f=new Fixture();
        var full=Ok(await f.List()).GetProperty("report");
        var selected=Ok(await f.List(q:"ALPHA",page:99,pageSize:25));
        var view=selected.GetProperty("view");var report=selected.GetProperty("report");var p=report.GetProperty("paged");
        Assert.Equal(99,view.GetProperty("requestedPage").GetInt32());
        Assert.Equal(1,p.GetProperty("page").GetInt32());Assert.Equal(25,p.GetProperty("pageSize").GetInt32());
        Assert.Equal(f.AlphaId,Assert.Single(p.GetProperty("items").EnumerateArray()).GetProperty("partnerId").GetInt32());
        Assert.Equal(full.GetProperty("arSummary").GetRawText(),report.GetProperty("arSummary").GetRawText());
        Assert.Equal(full.GetProperty("apSummary").GetRawText(),report.GetProperty("apSummary").GetRawText());
        var empty=Ok(await f.List(q:"NO-MATCH")).GetProperty("report").GetProperty("paged");
        Assert.Equal(0,empty.GetProperty("totalCount").GetInt32());Assert.Empty(empty.GetProperty("items").EnumerateArray());
        f.AssertReadOnly();
    }

    [Fact]
    public async Task DetailSameSelectedNativeIdCodeAndClassificationDateNoHiddenFields()
    {
        using var f=new Fixture();
        var date=DateTime.Today.AddDays(-1);
        var expected=(await f.Engine.GetPartnerAgingDetailAsync(f.AlphaId,date))!;
        var result=Ok(await f.Detail(f.AlphaId,"ALPHA",date));
        var v=result.GetProperty("view");var d=result.GetProperty("detail");
        Assert.Equal("aging-detail-v1",v.GetProperty("kind").GetString());
        Assert.Equal(A,v.GetProperty("orgId").GetGuid());Assert.Equal(ActorDigest(A),v.GetProperty("actorDigest").GetString());
        Assert.Equal(f.AlphaId,v.GetProperty("partnerId").GetInt32());Assert.Equal(Day(date),v.GetProperty("classificationDate").GetString());
        Assert.Equal(expected.Code,d.GetProperty("code").GetString());Assert.Equal(expected.ArBalance,d.GetProperty("arBalance").GetDecimal());
        Assert.Equal(expected.ApBalance,d.GetProperty("apBalance").GetDecimal());Assert.Equal(expected.Tt48ProvisionTotal,d.GetProperty("tt48ProvisionTotal").GetDecimal());
        var rows=d.GetProperty("arOpenItems").EnumerateArray().ToArray();
        Assert.Equal(expected.ArOpenItems.Count,rows.Length);
        for(int i=0;i<rows.Length;i++){Assert.Equal(expected.ArOpenItems[i].RemainingAmount,rows[i].GetProperty("remainingAmount").GetDecimal());Assert.False(rows[i].TryGetProperty("note",out _));Assert.False(rows[i].TryGetProperty("channelCode",out _));}
        Assert.DoesNotContain("SYN-HIDDEN",result.GetRawText());
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData("wrong-org")]
    [InlineData("wrong-actor")]
    [InlineData("missing-org")]
    [InlineData("missing-actor")]
    [InlineData("duplicate-org")]
    [InlineData("duplicate-actor")]
    [InlineData("revoked")]
    [InlineData("anonymous")]
    [InlineData("empty-actor")]
    [InlineData("ambiguous-actor")]
    [InlineData("space-actor")]
    [InlineData("inactive-org")]
    [InlineData("absent-org")]
    [InlineData("empty-org")]
    [InlineData("stale-db-scope")]
    public async Task UnverifiedScopeNeverReturnsAgingAmounts(string condition)
    {
        using var f=new Fixture(condition switch{"inactive-org"=>Inactive,"absent-org"=>Absent,"empty-org"=>Guid.Empty,_=>A});
        switch(condition)
        {
            case "wrong-org": f.Headers(B); break;
            case "stale-db-scope": f.Tenant.OrgId=B; f.Headers(B); break;
            case "wrong-actor": f.Headers(A,"OTHER"); break;
            case "missing-org": f.Controller.Request.Headers.Remove("X-Reconcile-Aging-Org"); break;
            case "missing-actor": f.Controller.Request.Headers.Remove("X-Reconcile-Aging-Actor"); break;
            case "duplicate-org": f.Controller.Request.Headers.Append("X-Reconcile-Aging-Org",A.ToString()); break;
            case "duplicate-actor": f.Controller.Request.Headers.Append("X-Reconcile-Aging-Actor",ActorDigest(A)); break;
            case "revoked": f.Controller.HttpContext.Items["vc_session_revoked"]=true; break;
            case "anonymous": f.Controller.HttpContext.User=new ClaimsPrincipal(new ClaimsIdentity()); break;
            case "empty-actor": f.Controller.HttpContext.User=Principal(""); break;
            case "ambiguous-actor": f.Controller.HttpContext.User=Principal(Actor,"OTHER"); break;
            case "space-actor": f.Controller.HttpContext.User=Principal(" "+Actor); break;
        }
        var result=Json(Assert.IsType<ConflictObjectResult>(await f.List()).Value);
        Assert.Single(result.EnumerateObject());Assert.Equal("aging-scope-unverified",result.GetProperty("error").GetString());
        Assert.Equal("private, no-store",f.Controller.Response.Headers["Cache-Control"].ToString());
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData("type")]
    [InlineData("wrong-direction")]
    [InlineData("query-whitespace")]
    [InlineData("query-long")]
    [InlineData("page")]
    [InlineData("zero-page")]
    [InlineData("size")]
    [InlineData("bad-size")]
    [InlineData("as-of")]
    [InlineData("duplicate")]
    [InlineData("unknown")]
    public async Task InvalidOptedInputNeverReturnsReport(string condition)
    {
        using var f=new Fixture();
        var result=await f.List(type:condition=="type"?null:condition=="wrong-direction"?"ar":"AR",
            q:condition=="query-whitespace"?" ALPHA ":condition=="query-long"?new string('A',201):null,
            page:condition=="page"?null:condition=="zero-page"?0:1,pageSize:condition=="size"?null:condition=="bad-size"?10:15,
            asOf:condition=="as-of"?DateTime.Today:null,
            extra:condition=="duplicate"?new[]{new KeyValuePair<string,string?>("page","1")}:
                condition=="unknown"?new[]{new KeyValuePair<string,string?>("unknown","1")}:null);
        var json=Json(Assert.IsType<BadRequestObjectResult>(result).Value);
        Assert.Single(json.EnumerateObject());Assert.Equal("aging-input-invalid",json.GetProperty("error").GetString());
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData("wrong-code")]
    [InlineData("foreign-id")]
    [InlineData("missing-id")]
    [InlineData("wrong-org")]
    public async Task WrongSelectedDetailCannotDiscloseRecord(string condition)
    {
        using var f=new Fixture();
        if(condition=="wrong-org")f.Headers(B);
        var result=await f.Detail(condition=="foreign-id"?f.ForeignId:condition=="missing-id"?999:f.AlphaId,
            condition=="wrong-code"?"OTHER":"ALPHA");
        var json=Json(Assert.IsType<ConflictObjectResult>(result).Value);
        Assert.Single(json.EnumerateObject());Assert.True(json.TryGetProperty("error",out _));
        f.AssertReadOnly();
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(1)]
    public async Task DetailOutsideClassificationWindowRejected(int days)
    {
        using var f=new Fixture();
        Assert.IsType<BadRequestObjectResult>(await f.Detail(f.AlphaId,"ALPHA",DateTime.Today.AddDays(days)));
        f.AssertReadOnly();
    }

    [Fact]
    public async Task LegacyShapeAndNativeDetailUnchanged()
    {
        using var f=new Fixture();
        var r=Ok(await f.List(opted:false));
        Assert.Equal(5,r.EnumerateObject().Count());Assert.False(r.TryGetProperty("view",out _));
        var result=Assert.IsType<OkObjectResult>(await f.Detail(f.AlphaId,"ALPHA",opted:false));
        Assert.IsType<PartnerAgingDetailDto>(result.Value);
        Assert.Contains("SYN-HIDDEN-NOTE",Json(result.Value).GetRawText());
        Assert.False(f.Controller.Response.Headers.ContainsKey("Cache-Control"));
        f.AssertReadOnly();
    }
}
