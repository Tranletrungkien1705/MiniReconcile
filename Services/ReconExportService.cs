using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Models;

namespace MiniReconcile.Services;

public sealed record TableExportRequest(
    string? Title,
    string? Subtitle,
    string? FileName,
    List<string>? Headers,
    List<List<object?>>? Rows,
    List<double>? ColumnWidths);

public interface IReconExportService
{
    Task<byte[]> ExportExcelAsync();
    Task<byte[]> ExportPdfAsync(int? statementId = null, int? partnerId = null);
    Task<byte[]> ExportAgingExcelAsync();
    Task<byte[]> ExportAgingPdfAsync();
    Task<byte[]> ExportBiExcelAsync();
    Task<byte[]> ExportBiPdfAsync();
    Task<byte[]> ExportConfirmationLetterPdfAsync(int? partnerId = null, int? statementId = null);
    Task<byte[]> ExportLeakageBiExcelAsync();
    Task<byte[]> ExportLeakageBiPdfAsync();
    byte[] ExportTableExcel(TableExportRequest req);
    byte[] ExportTablePdf(TableExportRequest req);
}

public sealed class ReconExportService : IReconExportService
{
    private readonly AppDbContext db;
    private readonly IReconService svc;
    private readonly ITenantContext tenant;
    private readonly IWave23ReconService? _w23;
    private const string TealHex = "#0F766E";

    public ReconExportService(AppDbContext db, IReconService svc, ITenantContext tenant)
        : this(db, svc, tenant, null) { }

    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public ReconExportService(AppDbContext db, IReconService svc, ITenantContext tenant, IWave23ReconService? w23)
    {
        this.db = db;
        this.svc = svc;
        this.tenant = tenant;
        _w23 = w23;
    }

    private IWave23ReconService W23 => _w23 ?? new Wave23ReconService(db, svc);

    public async Task<byte[]> ExportExcelAsync()
    {
        var balances = await svc.PartnerBalancesAsync();
        var statements = await svc.StatementsAsync(null);
        var entries = await db.Ledger.AsNoTracking()
            .Include(e => e.Partner)
            .OrderByDescending(e => e.EntryDate)
            .ThenByDescending(e => e.Id)
            .ToListAsync();
        var bankLines = await db.BankStatementLines.AsNoTracking().Include(b => b.Partner).OrderByDescending(b => b.TransactionDate).ToListAsync();
        var platLines = await db.PlatformCodLines.AsNoTracking().Include(p => p.Partner).OrderByDescending(p => p.SettlementDate).ToListAsync();
        var disputes = await db.DisputeTickets.AsNoTracking().OrderByDescending(d => d.UpdatedAt).ToListAsync();

        var stmtMap = statements.ToDictionary(s => s.Id);
        var today = DateTime.Today;

        using var wb = new XLWorkbook();

        // 1. Sao kê ngân hàng / Bút toán sổ cái
        var wsBank = wb.Worksheets.Add("Sao kê ngân hàng");
        WriteHeader(wsBank,
            ["STT", "Ngày CT", "Số chứng từ", "Mã ĐT", "Đối tác", "Nghiệp vụ", "Phát sinh Nợ", "Phát sinh Có", "Hạn TT", "Bảng đối soát", "Khớp lệnh", "Ghi chú"],
            [6, 13, 16, 14, 28, 14, 17, 17, 13, 18, 16, 28]);
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var r = i + 2;
            var stmtNo = e.StatementId.HasValue && stmtMap.TryGetValue(e.StatementId.Value, out var st) ? st.No : "—";
            wsBank.Cell(r, 1).Value = i + 1;
            wsBank.Cell(r, 2).Value = e.EntryDate.ToString("dd/MM/yyyy");
            wsBank.Cell(r, 3).Value = e.DocNo;
            wsBank.Cell(r, 4).Value = e.Partner?.Code ?? "";
            wsBank.Cell(r, 5).Value = e.Partner?.Name ?? "";
            wsBank.Cell(r, 6).Value = Ui.Ledger(e.Type);
            SetMoney(wsBank.Cell(r, 7), e.Type == LedgerType.Debit ? e.Amount : 0m);
            SetMoney(wsBank.Cell(r, 8), e.Type == LedgerType.Credit ? e.Amount : 0m);
            wsBank.Cell(r, 9).Value = e.DueDate?.ToString("dd/MM/yyyy") ?? "—";
            wsBank.Cell(r, 10).Value = stmtNo;
            wsBank.Cell(r, 11).Value = e.StatementId.HasValue ? "Đã khớp lệnh" : Ui.Match(e.MatchStatus).text;
            wsBank.Cell(r, 12).Value = e.Note ?? "";
        }

        // 2. Đối soát công nợ đối tác (tổng hợp + FIFO aging)
        var wsPartner = wb.Worksheets.Add("Đối soát công nợ");
        WriteHeader(wsPartner,
            ["STT", "Mã ĐT", "Tên đối tác", "Điện thoại", "Dư đầu kỳ", "Tổng Nợ", "Tổng Có", "Dư cuối kỳ", "Trong hạn", "0–30 ngày", "31–60 ngày", "61–90 ngày", ">90 ngày", "Tổng quá hạn"],
            [6, 14, 28, 14, 16, 16, 16, 16, 15, 15, 15, 15, 15, 16]);
        for (int i = 0; i < balances.Count; i++)
        {
            var b = balances[i];
            var es = entries.Where(e => e.PartnerId == b.Partner.Id).ToList();
            var debit = es.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount);
            var credit = es.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount);
            var r = i + 2;
            wsPartner.Cell(r, 1).Value = i + 1;
            wsPartner.Cell(r, 2).Value = b.Partner.Code;
            wsPartner.Cell(r, 3).Value = b.Partner.Name;
            wsPartner.Cell(r, 4).Value = b.Partner.Phone ?? "";
            SetMoney(wsPartner.Cell(r, 5), b.Partner.OpeningBalance);
            SetMoney(wsPartner.Cell(r, 6), debit);
            SetMoney(wsPartner.Cell(r, 7), credit);
            SetMoney(wsPartner.Cell(r, 8), b.Balance, bold: true);
            SetMoney(wsPartner.Cell(r, 9), b.Aging.Current);
            SetMoney(wsPartner.Cell(r, 10), b.Aging.B1_30);
            SetMoney(wsPartner.Cell(r, 11), b.Aging.B31_60);
            SetMoney(wsPartner.Cell(r, 12), b.Aging.B61_90);
            SetMoney(wsPartner.Cell(r, 13), b.Aging.Over90);
            SetMoney(wsPartner.Cell(r, 14), b.Overdue, bold: b.Overdue > 0);
        }

        // 3. Bảng đối soát định kỳ
        var wsStmt = wb.Worksheets.Add("Bảng đối soát");
        WriteHeader(wsStmt,
            ["STT", "Số bảng đối soát", "Mã ĐT", "Tên đối tác", "Từ ngày", "Đến ngày", "Đầu kỳ", "Phát sinh Nợ", "Phát sinh Có", "Cuối kỳ", "Trạng thái", "Ngày xác nhận", "Ghi chú khiếu nại"],
            [6, 20, 14, 28, 13, 13, 16, 16, 16, 16, 15, 16, 28]);
        for (int i = 0; i < statements.Count; i++)
        {
            var s = statements[i];
            var r = i + 2;
            wsStmt.Cell(r, 1).Value = i + 1;
            wsStmt.Cell(r, 2).Value = s.No;
            wsStmt.Cell(r, 3).Value = s.Partner?.Code ?? "";
            wsStmt.Cell(r, 4).Value = s.Partner?.Name ?? "";
            wsStmt.Cell(r, 5).Value = s.FromDate.ToString("dd/MM/yyyy");
            wsStmt.Cell(r, 6).Value = s.ToDate.ToString("dd/MM/yyyy");
            SetMoney(wsStmt.Cell(r, 7), s.OpeningBalance);
            SetMoney(wsStmt.Cell(r, 8), s.TotalDebit);
            SetMoney(wsStmt.Cell(r, 9), s.TotalCredit);
            SetMoney(wsStmt.Cell(r, 10), s.ClosingBalance, bold: true);
            wsStmt.Cell(r, 11).Value = Ui.Stmt(s.Status).text;
            wsStmt.Cell(r, 12).Value = s.ConfirmedAt?.ToString("dd/MM/yyyy") ?? "—";
            wsStmt.Cell(r, 13).Value = s.DisputeNote ?? "";
        }

        // 4. Lệch cần xử lý
        var wsDiff = wb.Worksheets.Add("Lệch cần xử lý");
        WriteHeader(wsDiff,
            ["STT", "Nhóm cảnh báo", "Số CT / Bảng", "Đối tác", "Ngày liên quan", "Giá trị cần xử lý", "Tình trạng", "Diễn giải / Đề xuất"],
            [6, 22, 20, 28, 14, 18, 20, 36]);
        int dr = 2, dIdx = 1;
        foreach (var s in statements.Where(x => x.Status == StatementStatus.Disputed || x.Status == StatementStatus.Sent))
        {
            wsDiff.Cell(dr, 1).Value = dIdx++;
            wsDiff.Cell(dr, 2).Value = s.Status == StatementStatus.Disputed ? "Khiếu nại đối soát" : "Chờ đối tác xác nhận";
            wsDiff.Cell(dr, 3).Value = s.No;
            wsDiff.Cell(dr, 4).Value = s.Partner?.Name ?? "";
            wsDiff.Cell(dr, 5).Value = s.ToDate.ToString("dd/MM/yyyy");
            SetMoney(wsDiff.Cell(dr, 6), s.ClosingBalance, bold: true);
            wsDiff.Cell(dr, 7).Value = Ui.Stmt(s.Status).text;
            wsDiff.Cell(dr, 8).Value = string.IsNullOrWhiteSpace(s.DisputeNote) ? "Đôn đốc đối tác phản hồi xác nhận số dư" : s.DisputeNote;
            dr++;
        }
        foreach (var b in balances.Where(x => x.Overdue > 0).OrderByDescending(x => x.Overdue))
        {
            wsDiff.Cell(dr, 1).Value = dIdx++;
            wsDiff.Cell(dr, 2).Value = "Công nợ quá hạn";
            wsDiff.Cell(dr, 3).Value = b.Partner.Code;
            wsDiff.Cell(dr, 4).Value = b.Partner.Name;
            wsDiff.Cell(dr, 5).Value = today.ToString("dd/MM/yyyy");
            SetMoney(wsDiff.Cell(dr, 6), b.Overdue, bold: true);
            wsDiff.Cell(dr, 7).Value = b.Aging.Over90 > 0 ? "Quá hạn >90 ngày" : "Quá hạn thanh toán";
            wsDiff.Cell(dr, 8).Value = "Gửi thông báo nhắc nợ & đối chiếu phiếu thu";
            dr++;
        }
        foreach (var t in disputes.Where(x => x.Status is not DisputeStatus.Resolved and not DisputeStatus.WriteOff))
        {
            wsDiff.Cell(dr, 1).Value = dIdx++;
            wsDiff.Cell(dr, 2).Value = $"Tranh chấp ({t.SourceChannel})";
            wsDiff.Cell(dr, 3).Value = t.TicketNo;
            wsDiff.Cell(dr, 4).Value = t.PartnerName ?? "—";
            wsDiff.Cell(dr, 5).Value = t.CreatedAt.ToString("dd/MM/yyyy");
            SetMoney(wsDiff.Cell(dr, 6), t.DiscrepancyAmount, bold: true);
            wsDiff.Cell(dr, 7).Value = Ui.Dispute(t.Status).text;
            wsDiff.Cell(dr, 8).Value = t.Title;
            dr++;
        }

        // 5. Đối soát 3 Chiều (Bank 112 + Sàn/COD)
        var ws3w = wb.Worksheets.Add("Đối soát 3 chiều");
        WriteHeader(ws3w,
            ["Nguồn", "Ngân hàng/Sàn", "Mã tham chiếu", "Ngày GD", "Số tiền / Net", "Phí / Thuế", "Trạng thái khớp", "Nhóm khớp", "Chênh lệch"],
            [14, 16, 20, 13, 17, 15, 20, 18, 15]);
        int r3 = 2;
        foreach (var b in bankLines)
        {
            ws3w.Cell(r3, 1).Value = "Ngân hàng 112";
            ws3w.Cell(r3, 2).Value = b.BankCode;
            ws3w.Cell(r3, 3).Value = b.BankRefNo;
            ws3w.Cell(r3, 4).Value = b.TransactionDate.ToString("dd/MM/yyyy");
            SetMoney(ws3w.Cell(r3, 5), b.Amount);
            SetMoney(ws3w.Cell(r3, 6), 0);
            ws3w.Cell(r3, 7).Value = Ui.Match(b.MatchStatus).text;
            ws3w.Cell(r3, 8).Value = b.MatchedGroupCode ?? "—";
            SetMoney(ws3w.Cell(r3, 9), b.VarianceAmount);
            r3++;
        }
        foreach (var p in platLines)
        {
            ws3w.Cell(r3, 1).Value = p.SourceType;
            ws3w.Cell(r3, 2).Value = p.PlatformCode;
            ws3w.Cell(r3, 3).Value = p.OrderCode;
            ws3w.Cell(r3, 4).Value = p.SettlementDate.ToString("dd/MM/yyyy");
            SetMoney(ws3w.Cell(r3, 5), p.NetPayoutAmount);
            SetMoney(ws3w.Cell(r3, 6), p.PlatformFee + p.TaxWithheld);
            ws3w.Cell(r3, 7).Value = Ui.Match(p.MatchStatus).text;
            ws3w.Cell(r3, 8).Value = p.MatchedGroupCode ?? "—";
            SetMoney(ws3w.Cell(r3, 9), p.VarianceAmount);
            r3++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportPdfAsync(int? statementId = null, int? partnerId = null)
    {
        var orgName = await ResolveOrgNameAsync();
        Statement? focusStmt = null;
        Partner? focusPartner = null;
        List<LedgerEntry> focusLines = [];

        if (statementId.HasValue)
        {
            focusStmt = await svc.GetStatementAsync(statementId.Value);
            if (focusStmt != null)
            {
                focusPartner = focusStmt.Partner;
                focusLines = await svc.StatementLinesAsync(focusStmt.Id);
            }
        }
        else if (partnerId.HasValue)
        {
            focusPartner = await svc.GetPartnerAsync(partnerId.Value);
            if (focusPartner != null)
                focusLines = await svc.LedgerAsync(focusPartner.Id);
        }

        var balances = await svc.PartnerBalancesAsync();
        var statements = await svc.StatementsAsync(null);
        var entries = await db.Ledger.AsNoTracking().Include(e => e.Partner).OrderByDescending(e => e.EntryDate).ToListAsync();

        var totalOpening = focusStmt?.OpeningBalance ?? focusPartner?.OpeningBalance ?? balances.Sum(b => b.Partner.OpeningBalance);
        var totalDebit = focusStmt?.TotalDebit ?? (focusPartner != null ? focusLines.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount) : entries.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount));
        var totalCredit = focusStmt?.TotalCredit ?? (focusPartner != null ? focusLines.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount) : entries.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount));
        var totalClosing = focusStmt?.ClosingBalance ?? (totalOpening + totalDebit - totalCredit);

        var periodText = focusStmt != null ? $"Từ {focusStmt.FromDate:dd/MM/yyyy} đến {focusStmt.ToDate:dd/MM/yyyy}" : $"Đến ngày {DateTime.Today:dd/MM/yyyy}";
        var docNo = focusStmt?.No ?? (focusPartner != null ? $"BB-{DateTime.Today:yyyyMM}-{focusPartner.Code}" : $"BB-{DateTime.Today:yyyyMMdd}-TONGHOP");
        var partnerPartyName = focusPartner != null ? $"{focusPartner.Name} ({focusPartner.Code})" : "Tất cả Đối tác / Đại lý trong hệ thống";

        using var pdf = new LowMemPdfWriter(
            "MINIRECONCILE · BIÊN BẢN ĐỐI CHIẾU CÔNG NỢ & KHỚP LỆNH SAO KÊ",
            focusStmt != null ? $"BIÊN BẢN ĐỐI CHIẾU {docNo}" : "BÁO CÁO ĐỐI CHIẾU CÔNG NỢ & TỔNG HỢP SAO KÊ",
            $"Bên A: {orgName} · Bên B: {partnerPartyName}",
            $"Kỳ: {periodText} | Lập lúc: {DateTime.Now:dd/MM/yyyy HH:mm}",
            $"MiniReconcile · Biên bản kế toán chuẩn · {docNo}",
            landscape: false);

        if (focusStmt != null || focusPartner != null)
        {
            pdf.AddKeyValueGridWithQr(
            [
                ("Số biên bản", docNo),
                ("Kỳ đối chiếu", periodText),
                ("Bên A (Chủ nợ)", orgName),
                ("Bên B (Đối chiếu)", partnerPartyName),
                ("Trạng thái", focusStmt != null ? Ui.Stmt(focusStmt.Status).text : "Sổ cái công nợ"),
                ("Số dư cuối kỳ", $"{totalClosing:N0} đ")
            ], $"MINIRECONCILE|{docNo}|{totalClosing:0}", docNo);
        }

        pdf.AddKpiRow(
        [
            ("Dư nợ đầu kỳ", $"{totalOpening:N0} đ"),
            ("Phát sinh Nợ", $"{totalDebit:N0} đ"),
            ("Phát sinh Có", $"{totalCredit:N0} đ"),
            ("Số dư cuối kỳ", $"{totalClosing:N0} đ")
        ]);

        if (focusStmt != null || focusPartner != null)
        {
            if (!string.IsNullOrWhiteSpace(focusStmt?.DisputeNote))
                pdf.AddNoteBox("Ghi chú khiếu nại / điều chỉnh", focusStmt.DisputeNote);

            pdf.AddSectionHeading($"1. CHI TIẾT CHỨNG TỪ & KHỚP LỆNH SAO KÊ ({focusLines.Count} BÚT TOÁN)");
            pdf.AddTable(
                ["STT", "Ngày CT", "Số chứng từ", "Nghiệp vụ", "Số tiền (VNĐ)", "Diễn giải / Trạng thái"],
                [0.4, 0.9, 1.1, 0.9, 1.1, 2.0],
                focusLines.Select((l, i) => (IReadOnlyList<string>)new[]
                {
                    (i + 1).ToString(), l.EntryDate.ToString("dd/MM/yyyy"), l.DocNo, Ui.Ledger(l.Type),
                    $"{l.Amount:N0}", $"{l.Note ?? "—"} {(l.StatementId.HasValue ? "[Đã đóng băng]" : $"[{Ui.Match(l.MatchStatus).text}]")}"
                }).ToList());
        }
        else
        {
            pdf.AddSectionHeading($"1. TỔNG HỢP CÔNG NỢ & TUỔI NỢ THEO ĐỐI TÁC ({balances.Count})");
            pdf.AddTable(
                ["Mã ĐT", "Tên đối tác", "Đầu kỳ", "Dư cuối kỳ", "Trong hạn", "Quá hạn"],
                [0.9, 2.0, 1.0, 1.0, 1.0, 1.0],
                balances.Select(b => (IReadOnlyList<string>)new[]
                {
                    b.Partner.Code, b.Partner.Name, $"{b.Partner.OpeningBalance:N0}",
                    $"{b.Balance:N0}", $"{b.Aging.Current:N0}", $"{b.Overdue:N0}"
                }).ToList());

            pdf.AddSectionHeading($"2. BẢNG ĐỐI SOÁT ĐỊNH KỲ & KHOẢN LỆCH ({statements.Count})");
            pdf.AddTable(
                ["Số bảng", "Đối tác", "Kỳ đối soát", "Dư cuối kỳ", "Trạng thái", "Ghi chú"],
                [1.1, 1.6, 1.1, 1.0, 0.9, 1.4],
                statements.Select(s => (IReadOnlyList<string>)new[]
                {
                    s.No, s.Partner?.Name ?? "—", $"{s.FromDate:dd/MM}–{s.ToDate:dd/MM/yy}",
                    $"{s.ClosingBalance:N0}", Ui.Stmt(s.Status).text, s.DisputeNote ?? (s.ConfirmedAt != null ? "Đã khớp" : "Chờ xác nhận")
                }).ToList());
        }

        pdf.AddSignatureRow("ĐẠI DIỆN BÊN A (ĐƠN VỊ LẬP)", orgName, "ĐẠI DIỆN BÊN B (ĐỐI TÁC)", focusPartner?.Name ?? "Đại diện Đối tác / Đại lý");
        return pdf.Finish();
    }

    public async Task<byte[]> ExportAgingExcelAsync()
    {
        var report = await svc.GetAgingReportAsync(DateTime.Today);
        using var wb = new XLWorkbook();

        var wsAr = wb.Worksheets.Add("TuoiNo_PhaiThu_AR");
        WriteHeader(wsAr,
            ["Mã ĐT", "Tên đối tác", "Phân loại", "Tổng phải thu", "Trong hạn", "0–30 ngày", "31–60 ngày", "61–90 ngày", ">90 ngày", "Quá hạn", "Tỷ lệ TT48", "Dự phòng TT48"],
            [14, 28, 14, 16, 15, 15, 15, 15, 15, 16, 12, 16]);
        for (int i = 0; i < report.ArRows.Count; i++)
        {
            var a = report.ArRows[i]; int r = i + 2;
            wsAr.Cell(r, 1).Value = a.Code;
            wsAr.Cell(r, 2).Value = a.Name;
            wsAr.Cell(r, 3).Value = a.PartnerType;
            SetMoney(wsAr.Cell(r, 4), a.TotalBalance, true);
            SetMoney(wsAr.Cell(r, 5), a.Current);
            SetMoney(wsAr.Cell(r, 6), a.B0_30);
            SetMoney(wsAr.Cell(r, 7), a.B31_60);
            SetMoney(wsAr.Cell(r, 8), a.B61_90);
            SetMoney(wsAr.Cell(r, 9), a.Over90);
            SetMoney(wsAr.Cell(r, 10), a.OverdueTotal, a.OverdueTotal > 0);
            wsAr.Cell(r, 11).Value = $"{a.Tt48RatePct}%";
            SetMoney(wsAr.Cell(r, 12), a.Tt48Provision, a.Tt48Provision > 0);
        }

        var wsAp = wb.Worksheets.Add("TuoiNo_PhaiTra_AP");
        WriteHeader(wsAp,
            ["Mã ĐT", "Tên NCC / NVC", "Phân loại", "Tổng phải trả", "Trong hạn", "0–30 ngày", "31–60 ngày", "61–90 ngày", ">90 ngày", "Quá hạn"],
            [14, 28, 14, 16, 15, 15, 15, 15, 15, 16]);
        for (int i = 0; i < report.ApRows.Count; i++)
        {
            var a = report.ApRows[i]; int r = i + 2;
            wsAp.Cell(r, 1).Value = a.Code;
            wsAp.Cell(r, 2).Value = a.Name;
            wsAp.Cell(r, 3).Value = a.PartnerType;
            SetMoney(wsAp.Cell(r, 4), a.TotalBalance, true);
            SetMoney(wsAp.Cell(r, 5), a.Current);
            SetMoney(wsAp.Cell(r, 6), a.B0_30);
            SetMoney(wsAp.Cell(r, 7), a.B31_60);
            SetMoney(wsAp.Cell(r, 8), a.B61_90);
            SetMoney(wsAp.Cell(r, 9), a.Over90);
            SetMoney(wsAp.Cell(r, 10), a.OverdueTotal, a.OverdueTotal > 0);
        }

        var wsTt48 = wb.Worksheets.Add("DuPhong_TT48_2019");
        WriteHeader(wsTt48, ["Nhóm quá hạn TT48/2019", "Tỷ lệ trích lập", "Giá trị công nợ gốc", "Số tiền dự phòng (TK 2293)"], [36, 16, 22, 24]);
        for (int i = 0; i < report.Tt48Tiers.Count; i++)
        {
            var t = report.Tt48Tiers[i]; int r = i + 2;
            wsTt48.Cell(r, 1).Value = t.Label;
            wsTt48.Cell(r, 2).Value = $"{t.RatePct}%";
            SetMoney(wsTt48.Cell(r, 3), t.ExposureAmount);
            SetMoney(wsTt48.Cell(r, 4), t.ProvisionAmount, true);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportAgingPdfAsync()
    {
        var orgName = await ResolveOrgNameAsync();
        var report = await svc.GetAgingReportAsync(DateTime.Today);

        using var pdf = new LowMemPdfWriter(
            "MINIRECONCILE · PHÂN TÍCH TUỔI NỢ AR/AP & TRÍCH LẬP DỰ PHÒNG TT48/2019",
            "BÁO CÁO TUỔI NỢ PHẢI THU (AR) & PHẢI TRẢ (AP)",
            $"Đơn vị: {orgName} · Ngày tính tuổi nợ: {report.AsOf:dd/MM/yyyy}",
            $"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniReconcile Aging & TT48/2019 Engine",
            landscape: true);

        pdf.AddKpiRow(
        [
            ("Tổng Phải thu (AR)", $"{report.ArSummary.TotalBalance:N0} đ"),
            ("AR Quá hạn", $"{report.ArSummary.OverdueTotal:N0} đ"),
            ("Dự phòng TT48/2019", $"{report.ArSummary.Tt48ProvisionTotal:N0} đ"),
            ("Tổng Phải trả (AP)", $"{report.ApSummary.TotalBalance:N0} đ"),
            ("AP Quá hạn", $"{report.ApSummary.OverdueTotal:N0} đ")
        ]);

        pdf.AddSectionHeading("1. BẢNG TUỔI NỢ PHẢI THU (AR — TK 131)");
        pdf.AddTable(
            ["Mã ĐT", "Đối tác", "Tổng AR", "Trong hạn", "0–30N", "31–60N", "61–90N", ">90N", "TT48 (%)", "Dự phòng"],
            [0.8, 1.9, 1.0, 0.9, 0.9, 0.9, 0.9, 0.9, 0.6, 1.0],
            report.ArRows.Select(a => (IReadOnlyList<string>)new[]
            {
                a.Code, a.Name, $"{a.TotalBalance:N0}", $"{a.Current:N0}", $"{a.B0_30:N0}",
                $"{a.B31_60:N0}", $"{a.B61_90:N0}", $"{a.Over90:N0}", $"{a.Tt48RatePct}%", $"{a.Tt48Provision:N0}"
            }).ToList());

        pdf.AddSectionHeading("2. BẢNG TUỔI NỢ PHẢI TRẢ (AP — TK 331)");
        pdf.AddTable(
            ["Mã ĐT", "Nhà cung cấp / Vận chuyển", "Tổng AP", "Trong hạn", "0–30N", "31–60N", "61–90N", ">90N", "Quá hạn"],
            [0.8, 2.2, 1.0, 1.0, 0.9, 0.9, 0.9, 0.9, 1.0],
            report.ApRows.Select(a => (IReadOnlyList<string>)new[]
            {
                a.Code, a.Name, $"{a.TotalBalance:N0}", $"{a.Current:N0}", $"{a.B0_30:N0}",
                $"{a.B31_60:N0}", $"{a.B61_90:N0}", $"{a.Over90:N0}", $"{a.OverdueTotal:N0}"
            }).ToList());

        return pdf.Finish();
    }

    public async Task<byte[]> ExportBiExcelAsync()
    {
        var aging = await svc.GetAgingReportAsync(DateTime.Today);
        var disputes = await svc.DisputesAsync();
        var bank = await db.BankStatementLines.AsNoTracking().ToListAsync();
        var plat = await db.PlatformCodLines.AsNoTracking().ToListAsync();

        using var wb = new XLWorkbook();

        var ws1 = wb.Worksheets.Add("TongHop_BI_3Chieu");
        WriteHeader(ws1, ["Nguồn dữ liệu", "Tổng dòng", "Đã khớp", "Chưa khớp", "Tranh chấp", "Tổng giá trị (VND)", "Chênh lệch (VND)"], [22, 12, 12, 12, 12, 20, 18]);
        ws1.Cell(2, 1).Value = "Ngân hàng 112";
        ws1.Cell(2, 2).Value = bank.Count;
        ws1.Cell(2, 3).Value = bank.Count(b => b.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched);
        ws1.Cell(2, 4).Value = bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched);
        ws1.Cell(2, 5).Value = bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Disputed);
        SetMoney(ws1.Cell(2, 6), bank.Sum(b => b.Amount), true);
        SetMoney(ws1.Cell(2, 7), bank.Sum(b => b.VarianceAmount));

        int r = 3;
        foreach (var g in plat.GroupBy(p => p.PlatformCode))
        {
            var list = g.ToList();
            ws1.Cell(r, 1).Value = g.Key;
            ws1.Cell(r, 2).Value = list.Count;
            ws1.Cell(r, 3).Value = list.Count(p => p.MatchStatus is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched);
            ws1.Cell(r, 4).Value = list.Count(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched);
            ws1.Cell(r, 5).Value = list.Count(p => p.MatchStatus == ThreeWayMatchStatus.Disputed);
            SetMoney(ws1.Cell(r, 6), list.Sum(p => p.NetPayoutAmount), true);
            SetMoney(ws1.Cell(r, 7), list.Sum(p => p.VarianceAmount));
            r++;
        }

        var ws2 = wb.Worksheets.Add("TranhChap_SLA");
        WriteHeader(ws2, ["Mã Ticket", "Tiêu đề", "Kênh nguồn", "Chứng từ", "Chênh lệch (VND)", "Trạng thái", "GL Write-off", "SLA"], [16, 36, 14, 18, 18, 22, 12, 18]);
        for (int i = 0; i < disputes.Count; i++)
        {
            var d = disputes[i]; int row = i + 2;
            ws2.Cell(row, 1).Value = d.TicketNo;
            ws2.Cell(row, 2).Value = d.Title;
            ws2.Cell(row, 3).Value = d.SourceChannel;
            ws2.Cell(row, 4).Value = d.RefDocNo ?? "—";
            SetMoney(ws2.Cell(row, 5), d.DiscrepancyAmount, true);
            ws2.Cell(row, 6).Value = Ui.Dispute(d.Status).text;
            ws2.Cell(row, 7).Value = d.WriteOffGlCode ?? "—";
            ws2.Cell(row, 8).Value = d.SlaDueAt.ToString("dd/MM/yyyy HH:mm");
        }

        var ws3 = wb.Worksheets.Add("RuiRo_TuoiNo_TT48");
        WriteHeader(ws3, ["Phân loại", "Tổng số dư", "Trong hạn", "0–30 ngày", "31–60 ngày", "61–90 ngày", ">90 ngày", "Dự phòng TT48"], [16, 18, 16, 16, 16, 16, 16, 18]);
        ws3.Cell(2, 1).Value = "Phải thu AR (131)";
        SetMoney(ws3.Cell(2, 2), aging.ArSummary.TotalBalance, true);
        SetMoney(ws3.Cell(2, 3), aging.ArSummary.Current);
        SetMoney(ws3.Cell(2, 4), aging.ArSummary.B0_30);
        SetMoney(ws3.Cell(2, 5), aging.ArSummary.B31_60);
        SetMoney(ws3.Cell(2, 6), aging.ArSummary.B61_90);
        SetMoney(ws3.Cell(2, 7), aging.ArSummary.Over90);
        SetMoney(ws3.Cell(2, 8), aging.ArSummary.Tt48ProvisionTotal, true);

        ws3.Cell(3, 1).Value = "Phải trả AP (331)";
        SetMoney(ws3.Cell(3, 2), aging.ApSummary.TotalBalance, true);
        SetMoney(ws3.Cell(3, 3), aging.ApSummary.Current);
        SetMoney(ws3.Cell(3, 4), aging.ApSummary.B0_30);
        SetMoney(ws3.Cell(3, 5), aging.ApSummary.B31_60);
        SetMoney(ws3.Cell(3, 6), aging.ApSummary.B61_90);
        SetMoney(ws3.Cell(3, 7), aging.ApSummary.Over90);
        SetMoney(ws3.Cell(3, 8), 0);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportBiPdfAsync()
    {
        var orgName = await ResolveOrgNameAsync();
        var aging = await svc.GetAgingReportAsync(DateTime.Today);
        var disputes = await svc.DisputesAsync();
        var bank = await db.BankStatementLines.AsNoTracking().ToListAsync();
        var plat = await db.PlatformCodLines.AsNoTracking().ToListAsync();
        var ledger = await db.Ledger.AsNoTracking().ToListAsync();

        bool IsM(ThreeWayMatchStatus s) => s is ThreeWayMatchStatus.AutoMatched or ThreeWayMatchStatus.MatchedWithTolerance or ThreeWayMatchStatus.ManualMatched;
        int total3w = bank.Count + plat.Count + ledger.Count;
        int matched3w = bank.Count(b => IsM(b.MatchStatus)) + plat.Count(p => IsM(p.MatchStatus)) + ledger.Count(l => IsM(l.MatchStatus));
        double matchPct = total3w > 0 ? Math.Round(matched3w * 100.0 / total3w, 1) : 0;
        var openDisp = disputes.Where(d => d.Status is not DisputeStatus.Resolved and not DisputeStatus.WriteOff).ToList();

        using var pdf = new LowMemPdfWriter(
            "MINIRECONCILE BI · BÁO CÁO QUẢN TRỊ ĐỐI SOÁT 3 CHIỀU & RỦI RO CÔNG NỢ",
            "BÁO CÁO BI ĐỐI SOÁT TÀI CHÍNH, TUỔI NỢ TT48 & SLA TRANH CHẤP",
            $"Đơn vị: {orgName} · Tỷ lệ khớp 3 chiều: {matchPct}%",
            $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniReconcile Executive BI · PdfSharpCore",
            landscape: true);

        pdf.AddKpiRow(
        [
            ("Tỷ lệ khớp 3 chiều", $"{matchPct}%"),
            ("Phải thu mở (AR)", $"{aging.ArSummary.TotalBalance:N0} đ"),
            ("Phải trả mở (AP)", $"{aging.ApSummary.TotalBalance:N0} đ"),
            ("Dự phòng TT48", $"{aging.ArSummary.Tt48ProvisionTotal:N0} đ"),
            ("Giá trị lệch đang mở", $"{openDisp.Sum(d => d.DiscrepancyAmount):N0} đ")
        ]);

        pdf.AddSectionHeading("1. HIỆU SUẤT KHỚP LỆNH THEO KÊNH NGUỒN (BANK 112 / SÀN / COD)");
        var sourceRows = new List<IReadOnlyList<string>>
        {
            new[]
            {
                "Ngân hàng 112", bank.Count.ToString(), bank.Count(b => IsM(b.MatchStatus)).ToString(),
                bank.Count(b => b.MatchStatus == ThreeWayMatchStatus.Unmatched).ToString(),
                $"{bank.Sum(b => b.Amount):N0}", $"{bank.Sum(b => b.VarianceAmount):N0}"
            }
        };
        foreach (var g in plat.GroupBy(p => p.PlatformCode))
        {
            var items = g.ToList();
            sourceRows.Add(new[]
            {
                g.Key, items.Count.ToString(), items.Count(p => IsM(p.MatchStatus)).ToString(),
                items.Count(p => p.MatchStatus == ThreeWayMatchStatus.Unmatched).ToString(),
                $"{items.Sum(p => p.NetPayoutAmount):N0}", $"{items.Sum(p => p.VarianceAmount):N0}"
            });
        }
        pdf.AddTable(["Nguồn", "Tổng dòng", "Đã khớp", "Chưa khớp", "Tổng giá trị (đ)", "Chênh lệch (đ)"], [1.4, 0.8, 0.8, 0.8, 1.3, 1.2], sourceRows);

        pdf.AddSectionHeading("2. DANH SÁCH PHIẾU TRANH CHẤP & SLA XỬ LÝ");
        pdf.AddTable(
            ["Mã Ticket", "Tiêu đề", "Kênh", "Chứng từ", "Chênh lệch (đ)", "Trạng thái", "GL Write-off"],
            [1.1, 2.4, 0.9, 1.1, 1.1, 1.3, 0.8],
            disputes.Select(d => (IReadOnlyList<string>)new[]
            {
                d.TicketNo, d.Title, d.SourceChannel, d.RefDocNo ?? "—",
                $"{d.DiscrepancyAmount:N0}", Ui.Dispute(d.Status).text, d.WriteOffGlCode ?? "—"
            }).ToList());

        return pdf.Finish();
    }

    public byte[] ExportTableExcel(TableExportRequest req)
    {
        var headers = req.Headers ?? new List<string>();
        var rows = req.Rows ?? new List<List<object?>>();
        var sheetName = SanitizeSheetName(string.IsNullOrWhiteSpace(req.Title) ? "DuLieu" : req.Title);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        var widths = new double[headers.Count];
        for (int c = 0; c < headers.Count; c++)
            widths[c] = req.ColumnWidths != null && c < req.ColumnWidths.Count && req.ColumnWidths[c] > 0
                ? req.ColumnWidths[c]
                : Math.Clamp((headers[c]?.Length ?? 10) + 8, 14, 38);

        WriteHeader(ws, headers.ToArray(), widths);
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            for (int c = 0; c < headers.Count; c++)
                SetCellValue(ws.Cell(r + 2, c + 1), c < row.Count ? row[c] : null);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportTablePdf(TableExportRequest req)
    {
        var headers = req.Headers ?? new List<string>();
        var rows = req.Rows ?? new List<List<object?>>();
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO DỮ LIỆU MINIRECONCILE" : req.Title.Trim();
        var subtitle = string.IsNullOrWhiteSpace(req.Subtitle)
            ? $"Tổng số dòng: {rows.Count} | Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}"
            : req.Subtitle.Trim();

        using var pdf = new LowMemPdfWriter(
            "MINIRECONCILE · XUẤT DỮ LIỆU BẢNG",
            title.ToUpperInvariant(),
            subtitle,
            $"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniReconcile 3-Way Financial Reconciliation",
            landscape: headers.Count > 5,
            size: LowMemPdfWriter.SizeFor(headers.Count));

        var weights = Enumerable.Range(0, headers.Count)
            .Select(i => req.ColumnWidths != null && i < req.ColumnWidths.Count && req.ColumnWidths[i] > 0 ? req.ColumnWidths[i] : 1.0)
            .ToArray();
        var strRows = rows
            .Select(r => (IReadOnlyList<string>)Enumerable.Range(0, headers.Count).Select(c => Stringify(c < r.Count ? r[c] : null)).ToArray())
            .ToList();
        pdf.AddTable(headers, weights, strRows);
        return pdf.Finish();
    }

    public async Task<byte[]> ExportConfirmationLetterPdfAsync(int? partnerId = null, int? statementId = null)
    {
        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(o => o.Id == tenant.OrgId);
        var orgName = org?.Name ?? "Đơn vị Kế toán — Đối soát Công nợ";

        Statement? stmt = null;
        if (statementId.HasValue) stmt = await svc.GetStatementAsync(statementId.Value);
        Partner? partner = stmt?.Partner ?? (partnerId.HasValue ? await svc.GetPartnerAsync(partnerId.Value) : await db.Partners.AsNoTracking().OrderBy(p => p.Id).FirstOrDefaultAsync());
        if (partner == null)
        {
            using var emptyPdf = new LowMemPdfWriter("THƯ XÁC NHẬN CÔNG NỢ ĐỐI TÁC", "KHÔNG TÌM THẤY ĐỐI TÁC", orgName, $"Ngày: {DateTime.Today:dd/MM/yyyy}", "MiniReconcile", false);
            return emptyPdf.Finish();
        }

        var detail = await svc.GetPartnerAgingDetailAsync(partner.Id, DateTime.Today);
        var arBal = detail?.ArBalance ?? await svc.BalanceOfAsync(partner.Id);
        var apBal = detail?.ApBalance ?? 0m;
        var netBal = arBal - apBal;
        var letterNo = stmt?.No ?? $"TXN-{DateTime.Today:yyyyMM}-{partner.Code}";
        var lines = stmt != null ? await svc.StatementLinesAsync(stmt.Id) : await svc.LedgerAsync(partner.Id);

        using var pdf = new LowMemPdfWriter(
            "THƯ XÁC NHẬN SỐ DƯ CÔNG NỢ ĐỊNH KỲ (TT200 / TT48)",
            $"THƯ XÁC NHẬN CÔNG NỢ — {partner.Name.ToUpperInvariant()}",
            $"Bên A: {orgName} (MST: {org?.TaxCode ?? "—"}) | Bên B: {partner.Code} (MST: {partner.TaxCode ?? "—"})",
            $"Số thư: {letterNo} | Ngày: {DateTime.Today:dd/MM/yyyy}",
            "Kính đề nghị Quý đối tác kiểm tra, ký đóng dấu xác nhận trong vòng 05 ngày làm việc",
            landscape: false);

        pdf.AddKeyValueGridWithQr(
            [
                ("Đơn vị gửi đối chiếu (Bên A)", orgName),
                ("Đối tác xác nhận (Bên B)", $"{partner.Code} — {partner.Name}"),
                ("Phải thu ròng (TK 131)", $"{arBal:N0} VNĐ"),
                ("Phải trả ròng (TK 331)", $"{apBal:N0} VNĐ"),
                ("Chênh lệch cấn trừ (AR - AP)", $"{netBal:N0} VNĐ"),
                ("Hạn mức tín dụng / Thanh toán", $"{partner.CreditLimit:N0} VNĐ · NET {partner.PaymentTermDays}N")
            ],
            $"MINIRECONCILE|CONFIRM|{letterNo}|{partner.Code}|{arBal:0}|{apBal:0}",
            "Quét QR / Xác nhận OTP");

        pdf.AddNoteBox("NỘI DUNG ĐỀ NGHỊ XÁC NHẬN SỐ DƯ",
            $"Tính đến ngày {(stmt?.ToDate ?? DateTime.Today):dd/MM/yyyy}, theo sổ kế toán chi tiết của {orgName}, tổng số dư công nợ phải thu từ Quý Đối tác là {arBal:N0} VNĐ và phải trả là {apBal:N0} VNĐ (Số dư thuần: {netBal:N0} VNĐ). Đề nghị Quý Đối tác xác nhận khớp hoặc ghi rõ khoản chênh lệch.");

        pdf.AddSectionHeading($"CHI TIẾT CHỨNG TỪ ĐỐI CHIẾU ({Math.Min(lines.Count, 25)} dòng gần nhất)");
        pdf.AddTable(
            ["STT", "Ngày CT", "Số chứng từ", "Loại", "Số tiền (VNĐ)", "Diễn giải"],
            [0.4, 0.9, 1.1, 0.7, 1.1, 2.2],
            lines.OrderByDescending(l => l.EntryDate).Take(25).Select((l, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), l.EntryDate.ToString("dd/MM/yyyy"), l.DocNo, Ui.Ledger(l.Type),
                $"{l.Amount:N0}", l.Note ?? "—"
            }).ToList());

        pdf.AddSignatureRow("ĐẠI DIỆN BÊN LẬP (KẾ TOÁN TRƯỞNG)", org?.LegalRepName ?? orgName, "ĐẠI DIỆN QUÝ ĐỐI TÁC (XÁC NHẬN)", $"{partner.Name} (Khớp ☐ / Lệch ☐)");
        return pdf.Finish();
    }

    public async Task<byte[]> ExportLeakageBiExcelAsync()
    {
        var bi = await W23.GetDsoLeakageBiAsync();
        using var wb = new XLWorkbook();

        var wsSum = wb.Worksheets.Add("DSO_CEI_STP");
        WriteHeader(wsSum, ["Chỉ số", "Giá trị", "Diễn giải"], [32, 22, 46]);
        var rows = new (string k, string v, string d)[]
        {
            ("DSO (Days Sales Outstanding)", $"{bi.Summary.DsoDays} ngày", "Số ngày thu hồi công nợ bình quân (Mục tiêu <= 35 ngày)"),
            ("CEI (Collection Effectiveness Index)", $"{bi.Summary.CeiPct}%", "Hiệu suất thu hồi công nợ ròng (Mục tiêu >= 85%)"),
            ("STP Rate (Auto-Match 3 Chiều)", $"{bi.Summary.StpRatePct}%", "Tỷ lệ tự động khớp không cần thao tác tay"),
            ("Match Rate theo Giá trị (%)", $"{bi.Summary.MatchValueRatePct}%", "Tỷ trọng giá trị giao dịch đã đối soát"),
            ("Tiền treo 3388 chưa định danh", $"{bi.Summary.UnidentifiedCash3388Value:N0} đ", $"{bi.Summary.UnidentifiedCash3388Count} món ({bi.Summary.Overdue3388Over48hCount} món >48h)"),
            ("Tổng rò rỉ phí sàn & COD", $"{bi.Summary.TotalLeakageValue:N0} đ", "Chênh lệch vượt ngưỡng hợp đồng sàn/NVC"),
            ("VAT >= 5 triệu đạt ĐK CK", $"{bi.Summary.VatOver5MCompliantCount} / {bi.Summary.VatOver5MCount}", "Kiểm soát không dùng tiền mặt theo NĐ 181/2025")
        };
        for (int i = 0; i < rows.Length; i++)
        {
            wsSum.Cell(i + 2, 1).Value = rows[i].k;
            wsSum.Cell(i + 2, 2).Value = rows[i].v;
            wsSum.Cell(i + 2, 3).Value = rows[i].d;
        }

        var wsWf = wb.Worksheets.Add("Marketplace_Waterfall");
        WriteHeader(wsWf, ["Sàn", "Số phiên", "GMV", "Voucher Shop", "Hoa hồng", "Phí TT", "Phí DV/PiShip", "Thuế NĐ117", "Net Kỳ vọng", "Thực về 112", "Rò rỉ phí"], [14, 10, 16, 14, 14, 14, 14, 14, 16, 16, 16]);
        for (int i = 0; i < bi.MarketplaceWaterfall.Count; i++)
        {
            var w = bi.MarketplaceWaterfall[i]; int r = i + 2;
            wsWf.Cell(r, 1).Value = w.ChannelCode; wsWf.Cell(r, 2).Value = w.OrderCount;
            SetMoney(wsWf.Cell(r, 3), w.Gmv); SetMoney(wsWf.Cell(r, 4), w.SellerVoucher);
            SetMoney(wsWf.Cell(r, 5), w.CommissionFee); SetMoney(wsWf.Cell(r, 6), w.PaymentFee);
            SetMoney(wsWf.Cell(r, 7), w.ServiceFee); SetMoney(wsWf.Cell(r, 8), w.WithheldTaxNd117);
            SetMoney(wsWf.Cell(r, 9), w.NetExpected, true); SetMoney(wsWf.Cell(r, 10), w.RealizedBank112);
            SetMoney(wsWf.Cell(r, 11), w.LeakageAmount, w.LeakageAmount > 0);
        }

        var wsCod = wb.Worksheets.Add("COD_3PL_Audit");
        WriteHeader(wsCod, ["NVC", "Tên đơn vị", "SLA (ngày)", "Gross COD", "Phí COD", "Net Kỳ vọng", "Đã thu", "Đang giữ COD", "Quá SLA", "Tuân thủ (%)", "Lệch"], [10, 24, 12, 16, 14, 16, 16, 16, 10, 12, 16]);
        for (int i = 0; i < bi.CodAudit.Count; i++)
        {
            var c = bi.CodAudit[i]; int r = i + 2;
            wsCod.Cell(r, 1).Value = c.CarrierCode; wsCod.Cell(r, 2).Value = c.CarrierName; wsCod.Cell(r, 3).Value = c.CodSlaDays;
            SetMoney(wsCod.Cell(r, 4), c.GrossCod); SetMoney(wsCod.Cell(r, 5), c.CodFee);
            SetMoney(wsCod.Cell(r, 6), c.NetExpected); SetMoney(wsCod.Cell(r, 7), c.RealizedCash);
            SetMoney(wsCod.Cell(r, 8), c.InCustodyCod); wsCod.Cell(r, 9).Value = c.OverSlaCount;
            wsCod.Cell(r, 10).Value = $"{c.SlaCompliantPct}%"; SetMoney(wsCod.Cell(r, 11), c.Variance, c.Variance > 0);
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportLeakageBiPdfAsync()
    {
        var orgName = await ResolveOrgNameAsync();
        var bi = await W23.GetDsoLeakageBiAsync();
        using var pdf = new LowMemPdfWriter(
            "MINIRECONCILE EXECUTIVE BI · DSO, MARKETPLACE WATERFALL, COD SLA & BANK 112 BRIDGE",
            "BÁO CÁO PHÂN TÍCH RÒ RỈ DOANH THU, DSO & TUÂN THỦ BANK 112",
            $"Đơn vị: {orgName} · STP Auto-Match: {bi.Summary.StpRatePct}%",
            $"Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniReconcile Wave 2/3 Leakage BI · PdfSharpCore",
            landscape: true);

        pdf.AddKpiRow(
        [
            ("DSO Bình quân", $"{bi.Summary.DsoDays} ngày"),
            ("CEI Thu hồi", $"{bi.Summary.CeiPct}%"),
            ("STP Auto-Match", $"{bi.Summary.StpRatePct}%"),
            ("Treo 3388 chưa ĐD", $"{bi.Summary.UnidentifiedCash3388Value:N0} đ"),
            ("Tổng rò rỉ Sàn/COD", $"{bi.Summary.TotalLeakageValue:N0} đ")
        ]);

        pdf.AddSectionHeading("1. WATERFALL 7 LỚP DOANH THU SÀN TMĐT (GMV -> PHÍ -> NĐ117 -> THỰC VỀ 112)");
        pdf.AddTable(
            ["Sàn", "GMV", "Hoa hồng", "Phí TT", "PiShip/DV", "Thuế NĐ117", "Net Kỳ vọng", "Thực về 112", "Rò rỉ phí"],
            [0.8, 1.1, 0.9, 0.9, 0.9, 0.9, 1.1, 1.1, 1.0],
            bi.MarketplaceWaterfall.Select(w => (IReadOnlyList<string>)new[]
            {
                w.ChannelCode, $"{w.Gmv:N0}", $"{w.CommissionFee:N0}", $"{w.PaymentFee:N0}",
                $"{w.ServiceFee:N0}", $"{w.WithheldTaxNd117:N0}", $"{w.NetExpected:N0}", $"{w.RealizedBank112:N0}", $"{w.LeakageAmount:N0}"
            }).ToList());

        pdf.AddSectionHeading("2. ĐỐI SOÁT COD ĐƠN VỊ VẬN CHUYỂN & CẦU BANK 112 (A + B - C - D = E)");
        pdf.AddTable(
            ["NVC COD", "SLA", "Gross COD", "Net Kỳ vọng", "Đang giữ COD", "Quá SLA", "Tuân thủ", "Chênh lệch"],
            [0.9, 0.6, 1.1, 1.1, 1.1, 0.7, 0.8, 1.0],
            bi.CodAudit.Select(c => (IReadOnlyList<string>)new[]
            {
                c.CarrierCode, $"T+{c.CodSlaDays}", $"{c.GrossCod:N0}", $"{c.NetExpected:N0}",
                $"{c.InCustodyCod:N0}", c.OverSlaCount.ToString(), $"{c.SlaCompliantPct}%", $"{c.Variance:N0}"
            }).ToList());

        var br = bi.BankReconBridge112;
        pdf.AddNoteBox("CẦU ĐỐI CHIẾU NGÂN HÀNG 112 (A + B - C - D = E)",
            $"Số dư cuối sao kê NH (A): {br.StatementClosingA:N0} đ | Tiền đang chuyển về (B): +{br.InTransitB:N0} đ | Ủy nhiệm chi chưa trừ (C): -{br.UnpresentedC:N0} đ | Tiền treo 3388 (D): -{br.Suspense3388D:N0} đ => Số dư sổ cái 112 (E): {br.Ledger112E:N0} đ (Chênh lệch cầu: {br.BridgeGap:N0} đ).");

        return pdf.Finish();
    }

    private async Task<string> ResolveOrgNameAsync()
    {
        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(o => o.Id == tenant.OrgId);
        return org?.Name ?? "Đơn vị Kế toán — Đối soát Công nợ";
    }

    private static void WriteHeader(IXLWorksheet ws, string[] headers, double[] widths)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(TealHex);
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Column(i + 1).Width = i < widths.Length ? widths[i] : 18;
        }
        ws.Row(1).Height = 24;
        ws.SheetView.FreezeRows(1);
    }

    private static void SetMoney(IXLCell cell, decimal val, bool bold = false)
    {
        cell.Value = val;
        cell.Style.NumberFormat.Format = "#,##0";
        if (bold) cell.Style.Font.Bold = true;
    }

    private static string SanitizeSheetName(string name)
    {
        foreach (var ch in new[] { ':', '\\', '/', '?', '*', '[', ']' }) name = name.Replace(ch, '_');
        return name.Length > 31 ? name[..31] : name;
    }

    private static void SetCellValue(IXLCell cell, object? raw)
    {
        if (raw is null) { cell.Value = ""; return; }
        if (raw is JsonElement je)
        {
            switch (je.ValueKind)
            {
                case JsonValueKind.Number when je.TryGetDecimal(out var dec): cell.Value = dec; return;
                case JsonValueKind.True: cell.Value = true; return;
                case JsonValueKind.False: cell.Value = false; return;
                case JsonValueKind.Null or JsonValueKind.Undefined: cell.Value = ""; return;
                default: cell.Value = je.ToString(); return;
            }
        }
        switch (raw)
        {
            case decimal d: cell.Value = d; break;
            case double dbl: cell.Value = dbl; break;
            case int i: cell.Value = i; break;
            case long l: cell.Value = l; break;
            case bool b: cell.Value = b; break;
            default: cell.Value = raw.ToString() ?? ""; break;
        }
    }

    private static string Stringify(object? raw)
    {
        if (raw is null) return "";
        if (raw is JsonElement je)
        {
            return je.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => "",
                JsonValueKind.True => "Có",
                JsonValueKind.False => "Không",
                _ => je.ToString()
            };
        }
        return raw.ToString() ?? "";
    }
}
