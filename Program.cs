using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MiniReconcile.Data;
using MiniReconcile.Models;
using MiniReconcile.Services;
using Serilog;
using VinaCore.Core;
using VinaCore.Core.Auth;
using VinaCore.Core.Copilot;

LowMemPdfWriter.EnsureFontResolver();
JwtSecurityTokenHandler.DefaultMapInboundClaims = false;
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
FleetObs.ConfigureLogger("minireconcile");

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();
builder.WebHost.UseUrls($"http://0.0.0.0:{Environment.GetEnvironmentVariable("PORT") ?? "8080"}");

var conn = Environment.GetEnvironmentVariable("CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=minirec.db";
var usePostgres = DbUtil.IsPostgres(conn);
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (usePostgres) o.UseNpgsql(DbUtil.ToNpgsql(conn));
    else o.UseSqlite(conn);
});
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<IReconService, ReconService>();
builder.Services.AddScoped<IWave23ReconService, Wave23ReconService>();
builder.Services.AddScoped<IReconExportService, ReconExportService>();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<StartupSeedState>();
builder.Services.AddSingleton<IVinaCopilotTool, GetAgingOverdueSummaryTool>();
builder.Services.AddSingleton<IVinaCopilotTool, ListOpenDisputesTool>();
builder.Services.AddSingleton<IVinaCopilotTool, RunThreeWayMatchJobTool>();
builder.Services.AddSingleton<IVinaCopilotTool, CheckPartnerCreditLimitTool>();
builder.Services.AddVinaCorePlatform(opts =>
{
    opts.ConnectionString = usePostgres ? DbUtil.ToNpgsql(conn) : conn;
    opts.SystemCode = "MiniReconcile";
    opts.ReadOnlyPostPaths = ["/api/v1/tolerance-rules/{id}/dry-run"]; // chỉ tính và xuất, không ghi dữ liệu
    opts.GeminiModel = Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? VinaGeminiOpenAiClient.DefaultGeminiModel;
    opts.ResolveActor = ReconcileCopilotHelper.ResolveActor;
    opts.Persona = new VinaCopilotPersona(
        BotName: "ReconcileCopilot",
        SystemCode: "MiniReconcile",
        RoleTitle: "Kế toán công nợ, Đối soát 3PL & Admin",
        WelcomeMessage: "Xin chào! Tôi là ReconcileCopilot (Gemini 3.5 Flash AI) — trợ lý Đối soát 3 Chiều & Công nợ AR/AP TT48 theo quy trình 7 bước. Tôi có thể tổng hợp tuổi nợ quá hạn, liệt kê tranh chấp đang mở, kiểm tra hạn mức tín dụng đối tác hoặc chạy khớp lệnh 3 chiều (qua Thẻ Xác Nhận).",
        SuggestedPrompts:
        [
            "Tổng hợp tuổi nợ AR/AP quá hạn và dự phòng TT48",
            "Danh sách tranh chấp và sai lệch đang mở",
            "Kiểm tra hạn mức tín dụng đối tác",
            "Chạy đối soát 3 chiều tự động ngay"
        ],
        SystemInstruction: "Bạn là ReconcileCopilot — trợ lý AI nghiệp vụ Kế toán Công nợ & Đối soát 3PL (MiniReconcile) vận hành trên Gemini 3.5 Flash. Luôn đọc tuổi nợ TT48, tranh chấp đối soát, hạn mức tín dụng đối tác và yêu cầu Thẻ Xác Nhận trước khi chạy đối soát 3 chiều.");
});
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownNetworks.Clear();
    o.KnownProxies.Clear();
});

var ssoAuthority = Environment.GetEnvironmentVariable("SSO_AUTHORITY") ?? "https://minisso-pw2f.onrender.com";
var ssoClientSecret = Environment.GetEnvironmentVariable("SSO_CLIENT_SECRET") ?? "";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.Authority = ssoAuthority;
    o.RequireHttpsMetadata = ssoAuthority.StartsWith("https");
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = ssoAuthority,
        ValidateAudience = false, ValidateLifetime = true, NameClaimType = "name", RoleClaimType = "role"
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (string.IsNullOrEmpty(ctx.Token) && ctx.Request.Cookies.TryGetValue("vc_access_token", out var cookieToken))
                ctx.Token = cookieToken;
            return Task.CompletedTask;
        }
    };
});
static bool IsAnonymousPath(PathString path)
{
    // Anonymous allowed only for health, auth, consent, copilot, and zero-login portal endpoints; everything outside /api (static files, SPA fallback) is public.
    if (path.StartsWithSegments("/health") || path.StartsWithSegments("/healthz")
        || path.StartsWithSegments("/api/auth") || path.StartsWithSegments("/api/v1/auth")
        || path.StartsWithSegments("/api/v1/consent") || path.StartsWithSegments("/api/v1/copilot")
        || path.StartsWithSegments("/api/v1/portal")) return true;
    return !path.StartsWithSegments("/api");
}
static AuthorizationPolicy BuildSecurePolicy() => new AuthorizationPolicyBuilder()
    .RequireAssertion(ctx =>
    {
        if (ctx.User.Identity?.IsAuthenticated == true) return true;
        var http = ctx.Resource as HttpContext
            ?? (ctx.Resource as Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext)?.HttpContext;
        return http != null && IsAnonymousPath(http.Request.Path);
    }).Build();

builder.Services.AddAuthorization(o => o.FallbackPolicy = BuildSecurePolicy());
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .SetIsOriginAllowed(origin =>
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var u)) return false;
        var h = u.Host.ToLowerInvariant();
        if (h == "localhost" || h == "127.0.0.1") return true;
        // Chỉ cho phép các host cụ thể; mở rộng qua biến môi trường CORS_ALLOWED_HOSTS (phân tách dấu phẩy).
        var allowedHosts = new[] { "minireconcile.onrender.com", "minisso-pw2f.onrender.com", "minisso-pw2f.onrender.com" }
            .Concat((Environment.GetEnvironmentVariable("CORS_ALLOWED_HOSTS") ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return allowedHosts.Contains(h, StringComparer.OrdinalIgnoreCase);
    })
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
builder.Services.AddFleetObs();
builder.Services.AddControllers(o => o.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter(BuildSecurePolicy())));

var app = builder.Build();
app.UseForwardedHeaders();

var seedState = app.Services.GetRequiredService<StartupSeedState>();
if (usePostgres && !app.Environment.IsEnvironment("Testing"))
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        _ = Task.Run(async () =>
        {
            for (var attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    await using var startupLock = await VinaCore.Core.Data.VinaSafeMigrator.LockStartupAsync(conn, "minireconcile");
                    using var scope = app.Services.CreateScope();
                    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
                    seedState.MarkReady();
                    Log.Information("MiniReconcile PostgreSQL background seeding completed.");
                    break;
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "MiniReconcile PostgreSQL seeding attempt {Attempt} failed.", attempt);
                    if (attempt < 3) await Task.Delay(3000);
                    else seedState.MarkFailed(ex);
                }
            }
        });
    });
}
else
{
    using var scope = app.Services.CreateScope();
    await Seeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    seedState.MarkReady();
}

app.UseFleetObs();
FleetObs.ReportLicense(ssoAuthority, "minireconcile");
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.Use(MiniReconcile.Services.AccountGate.InvokeAsync);

app.MapVinaSsoAuthEndpoints(o =>
{
    o.Authority = ssoAuthority;
    o.LegacyPasswordClientSecret = ssoClientSecret;
});

app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/api/auth"))
        await seedState.WaitReadyAsync(ctx.RequestAborted);
    await next();
});

app.Use(async (ctx, next) =>
{
    var key = ctx.Request.Headers["X-Api-Key"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(key)) ctx.Request.Cookies.TryGetValue(TenantContext.CookieName, out key);
    if (!string.IsNullOrWhiteSpace(key))
    {
        using var lookup = app.Services.CreateScope();
        var ldb = lookup.ServiceProvider.GetRequiredService<AppDbContext>();
        var org = await ldb.Orgs.FirstOrDefaultAsync(o => o.ApiKey == key && o.IsActive);
        if (org != null) ctx.RequestServices.GetRequiredService<ITenantContext>().OrgId = org.Id;
    }
    if (ctx.User.Identity?.IsAuthenticated == true)
        ctx.RequestServices.GetRequiredService<ITenantContext>().UserName = ctx.User.FindFirst("email")?.Value ?? ctx.User.FindFirst("sub")?.Value;
    await next();
});
app.Use(MiniReconcile.Services.SessionTenant.InvokeAsync);

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/healthz", () => Results.Ok(new { status = "ok", seeded = seedState.IsReady }));

app.MapGet("/api/whoami", (ClaimsPrincipal u) => Results.Ok(new
{
    app = "minireconcile",
    sub = u.FindFirst("sub")?.Value, name = u.Identity?.Name ?? u.FindFirst("name")?.Value,
    email = u.FindFirst("email")?.Value, tenant = u.FindFirst("tenant")?.Value,
    roles = u.FindAll("role").Select(c => c.Value)
})).RequireAuthorization();

app.MapGet("/api/summary", async (IReconService svc) =>
{
    var d = await svc.DashboardAsync();
    return Results.Ok(new { receivable = d.TotalReceivable, partners = d.PartnerCount, overdue = d.OverdueCount, pendingStatements = d.PendingStatements });
});

app.MapGet("/api/partner-balance", async (string code, IReconService svc, AppDbContext db) =>
{
    var p = await db.Partners.FirstOrDefaultAsync(x => x.Code == code.Trim());
    if (p == null) return Results.NotFound(new { code, found = false });
    var bal = await svc.BalanceOfAsync(p.Id);
    var aging = await svc.AgingForAsync(p.Id, DateTime.Today);
    var entries = await db.Ledger.AsNoTracking().Where(e => e.PartnerId == p.Id)
        .OrderByDescending(e => e.EntryDate).Take(10).ToListAsync();
    return Results.Ok(new
    {
        found = true, p.Code, p.Name, balance = bal, overdue = aging.Total - aging.Current,
        aging = new { current = aging.Current, d1_30 = aging.B1_30, d31_60 = aging.B31_60, d61_90 = aging.B61_90, over90 = aging.Over90 },
        recent = entries.Select(e => new { date = e.EntryDate.ToString("yyyy-MM-dd"), e.DocNo, type = e.Type == LedgerType.Debit ? "Nợ" : "Có", e.Amount, e.Note })
    });
});

app.MapPost("/api/ext/ledger", async (ExtLedgerDto dto, IReconService svc, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.PartnerCode)) return Results.BadRequest(new { error = "Cần PartnerCode." });
    if (dto.Amount <= 0) return Results.BadRequest(new { error = "Số tiền phải > 0." });
    var code = dto.PartnerCode.Trim().ToUpperInvariant();
    var p = await db.Partners.FirstOrDefaultAsync(x => x.Code == code);
    if (p == null)
    {
        var partnerName = string.IsNullOrWhiteSpace(dto.PartnerName) ? code : dto.PartnerName.Trim();
        await svc.CreatePartnerAsync(new Partner { Code = code, Name = partnerName });
        p = await db.Partners.FirstOrDefaultAsync(x => x.Code == code);
    }
    if (p == null) return Results.Problem("Không thể khởi tạo đối tác.");
    var date = DateTime.TryParse(dto.Date, out var dt) ? dt : DateTime.Today;
    var (ok, msg) = await svc.AddEntryAsync(new LedgerEntry
    {
        PartnerId = p.Id, Type = (LedgerType)dto.Type, Amount = dto.Amount, DocNo = dto.RefNo ?? "",
        EntryDate = date, DueDate = dto.Type == 0 ? date.AddDays(30) : null, Note = dto.Note
    });
    var bal = await svc.BalanceOfAsync(p.Id);
    return ok ? Results.Ok(new { ok, msg, partnerCode = p.Code, balance = bal }) : Results.BadRequest(new { ok, error = msg });
});

app.MapPost("/api/orgs/register", async (RegisterOrgDto dto, AppDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest(new { error = "Cần Name." });
    var org = new Org { Code = "ORG-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant(), Name = dto.Name.Trim(), ApiKey = "rec_" + Guid.NewGuid().ToString("N") };
    db.Orgs.Add(org); await db.SaveChangesAsync();
    return Results.Ok(new { orgId = org.Id, apiKey = org.ApiKey });
}).RequireAuthorization(p => p.RequireAssertion(c => c.User.Claims.Any(x => (x.Type is "role" or ClaimTypes.Role) && (x.Value is "Admin" or "SuperAdmin"))));

app.MapPost("/api/import/partners", async (List<ImportPartnerDto> rows, AppDbContext db, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu." });
    int added = 0, skipped = 0;
    var orgId = tc.OrgId;
    var existCodes = db.Partners.Where(p => p.OrgId == orgId).Select(p => p.Code).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.Code)) { skipped++; continue; }
        if (existCodes.Contains(row.Code.Trim())) { skipped++; continue; }
        db.Partners.Add(new Partner
        {
            OrgId = orgId, Code = row.Code.Trim(), Name = row.Name?.Trim() ?? row.Code.Trim(),
            Phone = row.Phone, Email = row.Email, OpeningBalance = row.OpeningBalance
        });
        existCodes.Add(row.Code.Trim()); added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
});

app.MapPost("/api/import/ledger", async (List<ImportLedgerDto> rows, AppDbContext db, ITenantContext tc) =>
{
    if (rows == null || rows.Count == 0) return Results.BadRequest(new { error = "Không có dữ liệu." });
    int added = 0, skipped = 0;
    var orgId = tc.OrgId;
    var existDocs = db.Ledger.Where(e => e.OrgId == orgId).Select(e => e.DocNo).ToHashSet();
    foreach (var row in rows)
    {
        if (string.IsNullOrWhiteSpace(row.DocNo) || string.IsNullOrWhiteSpace(row.PartnerCode)) { skipped++; continue; }
        if (existDocs.Contains(row.DocNo.Trim())) { skipped++; continue; }
        var partner = db.Partners.FirstOrDefault(p => p.OrgId == orgId && p.Code == row.PartnerCode.Trim());
        if (partner == null) { skipped++; continue; }
        var entryDate = row.EntryDate ?? DateTime.Today;
        db.Ledger.Add(new LedgerEntry
        {
            OrgId = orgId, PartnerId = partner.Id, DocNo = row.DocNo.Trim(),
            Type = row.IsCredit ? LedgerType.Credit : LedgerType.Debit,
            Amount = row.Amount, EntryDate = entryDate,
            DueDate = row.IsCredit ? null : entryDate.AddDays(30), Note = row.Note
        });
        existDocs.Add(row.DocNo.Trim()); added++;
    }
    await db.SaveChangesAsync();
    return Results.Ok(new { added, skipped, total = added + skipped });
});

app.MapControllers();
app.UseVinaCorePlatform();
app.MapFallbackToFile("index.html");
app.Run();

record RegisterOrgDto(string Name);
record ExtLedgerDto(string PartnerCode, string? PartnerName, int Type, decimal Amount, string? RefNo, string? Date, string? Note);
record ImportPartnerDto(string? Code, string? Name, string? Phone, string? Email, decimal OpeningBalance);
record ImportLedgerDto(string? DocNo, string? PartnerCode, bool IsCredit, decimal Amount, DateTime? EntryDate, string? Note);

sealed class StartupSeedState
{
    private readonly TaskCompletionSource _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public bool IsReady { get; private set; }
    public void MarkReady() { IsReady = true; _tcs.TrySetResult(); }
    public void MarkFailed(Exception ex) { _tcs.TrySetException(ex); }
    public async Task WaitReadyAsync(CancellationToken ct)
    {
        if (IsReady) return;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        await _tcs.Task.WaitAsync(cts.Token);
    }
}
