using System.Security.Claims;
using System.Text.RegularExpressions;
using MiniReconcile.Data;
using MiniReconcile.Models;
using VinaCore.Core.Copilot;

namespace MiniReconcile.Services;

public static class ReconcileCopilotHelper
{
    public static CopilotActorContext ResolveActor(HttpContext http)
    {
        var tid = http.RequestServices.GetService<ITenantContext>()?.OrgId;
        var tenantStr = tid.HasValue && tid.Value != Guid.Empty ? tid.Value.ToString() : null;

        if (http.User.Identity?.IsAuthenticated == true)
        {
            var uid = http.User.FindFirstValue("sub")
                ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? http.User.FindFirstValue("email")
                ?? http.User.Identity.Name
                ?? "recon-user";

            var roles = http.User.FindAll(ClaimTypes.Role)
                .Concat(http.User.FindAll("role"))
                .Concat(http.User.FindAll("roles"))
                .SelectMany(c => c.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (roles.Count == 0)
                roles.Add("ArApAccountant");

            return new CopilotActorContext(
                uid,
                http.User.FindFirstValue("email") ?? http.User.FindFirstValue(ClaimTypes.Email),
                http.User.FindFirstValue("name") ?? http.User.FindFirstValue(ClaimTypes.Name) ?? uid,
                roles,
                tenantStr,
                http.Connection.RemoteIpAddress?.ToString());
        }

        if (http.Request.Headers.TryGetValue("X-Copilot-Role", out var roleHdr) && !string.IsNullOrWhiteSpace(roleHdr))
        {
            var requestedRoles = roleHdr.ToString()
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
            return new CopilotActorContext(
                UserId: http.Request.Headers["X-Copilot-User"].FirstOrDefault() ?? "header-actor",
                Email: null,
                FullName: "Kế toán Đối soát",
                Roles: requestedRoles.Count > 0 ? requestedRoles : ["Guest"],
                TenantId: tenantStr,
                IpAddress: http.Connection.RemoteIpAddress?.ToString());
        }

        return new CopilotActorContext(
            UserId: "recon_specialist",
            Email: null,
            FullName: "Kế toán Công nợ & Đối soát 3PL",
            Roles: ["ArApAccountant", "Recon3PL"],
            TenantId: tenantStr,
            IpAddress: http.Connection.RemoteIpAddress?.ToString());
    }

    public static IServiceScope CreateTenantScope(IServiceScopeFactory scopeFactory, CopilotActorContext actor)
    {
        var scope = scopeFactory.CreateScope();
        if (!string.IsNullOrWhiteSpace(actor.TenantId) && Guid.TryParse(actor.TenantId, out var oid) && oid != Guid.Empty)
        {
            scope.ServiceProvider.GetRequiredService<ITenantContext>().OrgId = oid;
        }
        return scope;
    }
}

public sealed class GetAgingOverdueSummaryTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "get_aging_overdue_summary";
    public string DisplayName => "Tổng hợp Tuổi nợ AR/AP & Dự phòng TT48";
    public string Description => "Đọc báo cáo tuổi nợ Phải thu (131), Phải trả (331), tổng nợ quá hạn và mức trích lập dự phòng Thông tư 48.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["ArApAccountant", "Recon3PL", "Accountant", "Manager", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("query", "string", "Câu hỏi tổng hợp tuổi nợ AR/AP", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "tuoi no", "qua han", "ar/ap", "du phong tt48", "tt48", "aging", "cong no qua han"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = ReconcileCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var svc = scope.ServiceProvider.GetRequiredService<IReconService>();
        var aging = await svc.GetAgingReportAsync(DateTime.Today);

        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Phải thu (AR 131)", $"{aging.ArSummary.TotalBalance:N0} đ", $"{aging.ArSummary.OverdueTotal:N0} đ", $"{aging.ArSummary.Tt48ProvisionTotal:N0} đ", $"{aging.ArRows.Count} đối tác" },
            new[] { "Phải trả (AP 331)", $"{aging.ApSummary.TotalBalance:N0} đ", $"{aging.ApSummary.OverdueTotal:N0} đ", $"{aging.ApSummary.Tt48ProvisionTotal:N0} đ", $"{aging.ApRows.Count} đối tác" }
        };
        foreach (var r in aging.ArRows.Where(x => x.OverdueTotal > 0).OrderByDescending(x => x.OverdueTotal).Take(5))
        {
            rows.Add([$"{r.Code} · {r.Name}", $"{r.TotalBalance:N0} đ", $"{r.OverdueTotal:N0} đ", $"{r.Tt48Provision:N0} đ", $"Trễ {r.MaxDaysOverdue} ngày ({r.Tt48RatePct}%)"]);
        }

        return new CopilotToolResult(
            Summary: $"Tuổi nợ AR (131): tổng dư {aging.ArSummary.TotalBalance:N0} đ (quá hạn {aging.ArSummary.OverdueTotal:N0} đ, dự phòng TT48 {aging.ArSummary.Tt48ProvisionTotal:N0} đ). Tuổi nợ AP (331): {aging.ApSummary.TotalBalance:N0} đ (quá hạn {aging.ApSummary.OverdueTotal:N0} đ).",
            Table: new CopilotTableData("Báo cáo Tuổi nợ AR/AP & Dự phòng TT48", ["Nhóm / Đối tác", "Tổng công nợ", "Quá hạn", "Dự phòng TT48", "Chi tiết"], rows),
            ExportLinks:
            [
                new("Xuất Excel Tuổi nợ AR/AP", "xlsx", "/api/v1/export/aging.xlsx"),
                new("In / Tải PDF Tuổi nợ", "pdf", "/api/v1/export/aging.pdf")
            ]);
    }
}

public sealed class ListOpenDisputesTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_open_disputes";
    public string DisplayName => "Danh sách Tranh chấp & Sai lệch Đang mở";
    public string Description => "Liệt kê các phiếu tranh chấp đối soát 3 chiều (Bank/Sàn/COD/Sổ cái) chưa giải quyết.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["ArApAccountant", "Recon3PL", "Accountant", "Manager", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("query", "string", "Từ khóa lọc tranh chấp hoặc kênh sàn/NVC", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "tranh chap", "sai lech", "dispute", "khieu nai", "phieu tranh chap", "ngoai le"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = ReconcileCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var svc = scope.ServiceProvider.GetRequiredService<IReconService>();
        var all = await svc.DisputesAsync();

        var open = all
            .Where(d => d.Status is DisputeStatus.Unmatched or DisputeStatus.Investigating or DisputeStatus.Disputed)
            .OrderByDescending(d => Math.Abs(d.DiscrepancyAmount))
            .ToList();

        var shown = open.Take(8).ToList();
        var rows = shown.Select(d => (IReadOnlyList<string>)
        [
            d.TicketNo,
            d.SourceChannel,
            d.PartnerName ?? d.PartnerCode ?? "-",
            d.ReasonCode,
            $"{d.DiscrepancyAmount:N0} đ",
            d.Status.ToString(),
            d.Title
        ]).ToList();

        var totalVariance = open.Sum(d => Math.Abs(d.DiscrepancyAmount));
        return new CopilotToolResult(
            Summary: $"Có {open.Count}/{all.Count} phiếu tranh chấp đang mở cần xử lý với tổng chênh lệch {totalVariance:N0} đ.",
            Table: new CopilotTableData("Tranh chấp & Ngoại lệ Đối soát Đang mở", ["Mã phiếu", "Kênh", "Đối tác", "Mã lý do", "Chênh lệch", "Trạng thái", "Nội dung"], rows),
            ExportLinks:
            [
                new("Xuất Excel Đối soát", "xlsx", "/api/v1/export/reconcile.xlsx"),
                new("In / Tải PDF Biên bản", "pdf", "/api/v1/export/reconcile.pdf")
            ]);
    }
}

public sealed class RunThreeWayMatchJobTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "run_three_way_match_job";
    public string DisplayName => "Chạy Đối soát Khớp lệnh 3 Chiều Tự động";
    public string Description => "Thực thi tác vụ đối soát tự động Ngân hàng 112 ↔ Sàn/COD 3PL ↔ Sổ cái 131 theo ngưỡng dung sai (yêu cầu xác nhận trên Thẻ Xác Nhận).";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["ArApAccountant", "Recon3PL", "Manager", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("ruleId", "number", "ID quy tắc ngưỡng dung sai (tùy chọn)", false),
        new("query", "string", "Mô tả yêu cầu chạy đối soát 3 chiều", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "doi soat 3 chieu", "chay doi soat", "khop lenh", "3-way", "3 chieu", "run three way"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = ReconcileCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var svc = scope.ServiceProvider.GetRequiredService<IReconService>();

        int? ruleId = null;
        if (arguments.TryGetValue("ruleId", out var rVal) && rVal is not null && int.TryParse(rVal.ToString(), out var parsedId) && parsedId > 0)
            ruleId = parsedId;

        var result = await svc.RunThreeWayMatchAsync(ruleId);
        var batchCode = result.MatchGroups.FirstOrDefault() ?? $"3WAY-{DateTime.UtcNow:yyyyMMddHHmm}";

        IReadOnlyList<IReadOnlyList<string>> rows =
        [
            ["Khớp chính xác (Exact Match)", result.MatchedExact.ToString("N0"), "Tài khoản 112 ↔ Sàn/COD ↔ 131"],
            ["Khớp trong ngưỡng dung sai", result.MatchedWithTolerance.ToString("N0"), $"Tổng chênh lệch dung sai {result.TotalVariance:N0} đ"],
            ["Tổng giá trị đã khớp", $"{result.TotalMatchedValue:N0} đ", $"{result.MatchGroups.Count} nhóm khớp lệnh"],
            ["Phiếu sai lệch / Tranh chấp tạo mới", result.TicketsCreated.ToString("N0"), $"{result.DisputedCount} dòng cần kiểm tra"],
            ["Chưa khớp còn lại", $"NH: {result.RemainingUnmatchedBank} · Sàn: {result.RemainingUnmatchedPlatform} · Sổ cái: {result.RemainingUnmatchedLedger}", "Theo dõi ở Bàn làm việc 3 Chiều"]
        ];

        return new CopilotToolResult(
            Summary: $"Đã chạy đối soát 3 chiều: khớp {result.MatchedExact} giao dịch chính xác + {result.MatchedWithTolerance} giao dịch trong ngưỡng dung sai (tổng giá trị khớp {result.TotalMatchedValue:N0} đ), phát hiện {result.DisputedCount} sai lệch.",
            Table: new CopilotTableData("Kết quả Chạy Đối soát 3 Chiều", ["Hạng mục", "Số lượng / Giá trị", "Ghi chú"], rows),
            ExportLinks:
            [
                new("Xuất Excel Đối soát", "xlsx", "/api/v1/export/reconcile.xlsx"),
                new("In / Tải PDF Đối soát", "pdf", "/api/v1/export/reconcile.pdf")
            ],
            EntityCode: batchCode);
    }
}

public sealed class CheckPartnerCreditLimitTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "check_partner_credit_limit";
    public string DisplayName => "Kiểm tra Hạn mức Tín dụng & Công nợ Đối tác";
    public string Description => "Tra cứu số dư công nợ hiện hành so với hạn mức tín dụng (CreditLimit), mức quá hạn và trạng thái Active/CreditHold của đối tác.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["ArApAccountant", "Recon3PL", "Accountant", "Manager", "Admin"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("partnerCode", "string", "Mã hoặc tên đối tác (VD: Shopee, GHTK, Đại lý)", false),
        new("query", "string", "Câu hỏi kiểm tra hạn mức đối tác", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "han muc tin dung", "han muc", "tin dung doi tac", "du no doi tac", "credit limit", "kiem tra han muc", "vuot han muc"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        using var scope = ReconcileCopilotHelper.CreateTenantScope(scopeFactory, actor);
        var svc = scope.ServiceProvider.GetRequiredService<IReconService>();
        var balances = await svc.PartnerBalancesAsync();

        var codeArg = arguments.TryGetValue("partnerCode", out var pv) ? pv?.ToString()?.Trim() : null;
        var rawQuery = arguments.TryGetValue("query", out var qv) ? qv?.ToString() ?? "" : "";
        var filterTerm = !string.IsNullOrWhiteSpace(codeArg) ? codeArg : ExtractPartnerFilter(rawQuery);

        var matched = string.IsNullOrWhiteSpace(filterTerm)
            ? balances
            : balances.Where(b =>
                b.Partner.Code.Contains(filterTerm, StringComparison.OrdinalIgnoreCase)
                || b.Partner.Name.Contains(filterTerm, StringComparison.OrdinalIgnoreCase)).ToList();

        if (matched.Count == 0) matched = balances;

        var ordered = matched
            .OrderByDescending(b => b.Partner.CreditLimit > 0 ? b.Balance / b.Partner.CreditLimit : 0m)
            .ThenByDescending(b => b.Overdue)
            .Take(8)
            .ToList();

        var rows = ordered.Select(b =>
        {
            var limit = b.Partner.CreditLimit;
            var pct = limit > 0 ? $"{b.Balance * 100m / limit:N1}%" : "Không giới hạn";
            return (IReadOnlyList<string>)
            [
                b.Partner.Code,
                b.Partner.Name,
                b.Partner.PartnerType,
                $"{b.Balance:N0} đ",
                limit > 0 ? $"{limit:N0} đ" : "-",
                pct,
                $"{b.Overdue:N0} đ",
                b.Partner.Status
            ];
        }).ToList();

        var highRiskCount = balances.Count(b => b.Partner.CreditLimit > 0 && b.Balance >= b.Partner.CreditLimit * 0.85m);
        return new CopilotToolResult(
            Summary: $"Theo dõi {balances.Count} đối tác: {highRiskCount} đối tác sử dụng >= 85% hạn mức tín dụng hoặc vượt hạn mức. Hiển thị {rows.Count} đối tác trọng tâm.",
            Table: new CopilotTableData("Kiểm soát Hạn mức Tín dụng Đối tác", ["Mã ĐT", "Tên đối tác", "Nhóm", "Dư nợ", "Hạn mức", "% Dùng", "Quá hạn", "Trạng thái"], rows),
            ExportLinks:
            [
                new("Xuất Excel Đối soát", "xlsx", "/api/v1/export/reconcile.xlsx"),
                new("In / Tải PDF Đối soát", "pdf", "/api/v1/export/reconcile.pdf")
            ],
            EntityCode: ordered.FirstOrDefault()?.Partner.Code);
    }

    private static string? ExtractPartnerFilter(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return null;
        var clean = Regex.Replace(query, @"(kiểm tra|tra cứu|xem|hạn mức|tín dụng|công nợ|dư nợ|vượt hạn mức|đối tác|của|cho)", "", RegexOptions.IgnoreCase).Trim();
        return clean.Length >= 2 ? clean : null;
    }
}
