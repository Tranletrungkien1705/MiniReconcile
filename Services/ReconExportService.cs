using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniReconcile.Data;
using MiniReconcile.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MiniReconcile.Services;

public interface IReconExportService
{
    Task<byte[]> ExportExcelAsync();
    Task<byte[]> ExportPdfAsync(int? statementId = null, int? partnerId = null);
}

public sealed class ReconExportService(AppDbContext db, IReconService svc, ITenantContext tenant) : IReconExportService
{
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";
    private const string TealHex = "#0F766E";

    static ReconExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> ExportExcelAsync()
    {
        var balances = await svc.PartnerBalancesAsync();
        var statements = await svc.StatementsAsync(null);
        var entries = await db.Ledger.AsNoTracking()
            .Include(e => e.Partner)
            .OrderByDescending(e => e.EntryDate)
            .ThenByDescending(e => e.Id)
            .ToListAsync();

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
            wsBank.Cell(r, 7).Value = e.Type == LedgerType.Debit ? e.Amount : 0m;
            wsBank.Cell(r, 7).Style.NumberFormat.Format = "#,##0";
            wsBank.Cell(r, 8).Value = e.Type == LedgerType.Credit ? e.Amount : 0m;
            wsBank.Cell(r, 8).Style.NumberFormat.Format = "#,##0";
            wsBank.Cell(r, 9).Value = e.DueDate?.ToString("dd/MM/yyyy") ?? "—";
            wsBank.Cell(r, 10).Value = stmtNo;
            wsBank.Cell(r, 11).Value = e.StatementId.HasValue ? "Đã khớp lệnh" : "Chưa đối soát";
            wsBank.Cell(r, 12).Value = e.Note ?? "";
        }

        // 2. Đối soát công nợ đối tác (tổng hợp + FIFO aging)
        var wsPartner = wb.Worksheets.Add("Đối soát công nợ");
        WriteHeader(wsPartner,
            ["STT", "Mã ĐT", "Tên đối tác", "Điện thoại", "Dư đầu kỳ", "Tổng Nợ", "Tổng Có", "Dư cuối kỳ", "Trong hạn", "1–30 ngày", "31–60 ngày", "61–90 ngày", ">90 ngày", "Tổng quá hạn"],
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

        // 4. Lệch cần xử lý (Khiếu nại, Quá hạn, Chưa khớp sao kê)
        var wsDiff = wb.Worksheets.Add("Lệch cần xử lý");
        WriteHeader(wsDiff,
            ["STT", "Nhóm cảnh báo", "Số CT / Bảng", "Đối tác", "Ngày liên quan", "Giá trị cần xử lý", "Tình trạng", "Diễn giải / Đề xuất"],
            [6, 20, 20, 28, 14, 18, 18, 36]);
        int dr = 2;
        int dIdx = 1;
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
        foreach (var e in entries.Where(x => x.StatementId == null))
        {
            wsDiff.Cell(dr, 1).Value = dIdx++;
            wsDiff.Cell(dr, 2).Value = "Bút toán chưa khớp bảng";
            wsDiff.Cell(dr, 3).Value = e.DocNo;
            wsDiff.Cell(dr, 4).Value = e.Partner?.Name ?? "";
            wsDiff.Cell(dr, 5).Value = e.EntryDate.ToString("dd/MM/yyyy");
            SetMoney(wsDiff.Cell(dr, 6), e.Amount);
            wsDiff.Cell(dr, 7).Value = "Chưa đóng băng";
            wsDiff.Cell(dr, 8).Value = "Đưa vào bảng đối soát kỳ tiếp theo";
            dr++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportPdfAsync(int? statementId = null, int? partnerId = null)
    {
        var org = await db.Orgs.AsNoTracking().FirstOrDefaultAsync(o => o.Id == tenant.OrgId);
        var orgName = org?.Name ?? "Đơn vị Kế toán — Đối soát Công nợ";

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

        var totalOpening = focusStmt != null
            ? focusStmt.OpeningBalance
            : focusPartner != null
                ? focusPartner.OpeningBalance
                : balances.Sum(b => b.Partner.OpeningBalance);

        var totalDebit = focusStmt != null
            ? focusStmt.TotalDebit
            : focusPartner != null
                ? focusLines.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount)
                : entries.Where(e => e.Type == LedgerType.Debit).Sum(e => e.Amount);

        var totalCredit = focusStmt != null
            ? focusStmt.TotalCredit
            : focusPartner != null
                ? focusLines.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount)
                : entries.Where(e => e.Type == LedgerType.Credit).Sum(e => e.Amount);

        var totalClosing = focusStmt != null
            ? focusStmt.ClosingBalance
            : totalOpening + totalDebit - totalCredit;

        var periodText = focusStmt != null
            ? $"Từ {focusStmt.FromDate:dd/MM/yyyy} đến {focusStmt.ToDate:dd/MM/yyyy}"
            : $"Đến ngày {DateTime.Today:dd/MM/yyyy}";

        var docNo = focusStmt != null
            ? focusStmt.No
            : focusPartner != null
                ? $"BB-{DateTime.Today:yyyyMM}-{focusPartner.Code}"
                : $"BB-{DateTime.Today:yyyyMMdd}-TONGHOP";

        var partnerPartyName = focusPartner != null
            ? $"{focusPartner.Name} ({focusPartner.Code})"
            : "Tất cả Đối tác / Đại lý trong hệ thống";

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(26);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(orgName.ToUpperInvariant()).Bold().FontSize(9.5f).FontColor(TealHex);
                            c.Item().Text("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM").Bold().FontSize(8.5f);
                            c.Item().Text("Độc lập - Tự do - Hạnh phúc").FontSize(8).Underline();
                        });
                        row.ConstantItem(175).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Số biên bản: {docNo}").Bold().FontSize(9).FontColor(TealHex);
                            c.Item().Text($"Kỳ đối chiếu: {periodText}").FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text($"Ngày lập: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    });
                    col.Item().PaddingTop(8).AlignCenter().Text("BIÊN BẢN ĐỐI CHIẾU CÔNG NỢ & KHỚP LỆNH SAO KÊ")
                        .Bold().FontSize(13.5f).FontColor("#0F172A");
                    col.Item().PaddingTop(4).LineHorizontal(1.5f).LineColor(TealHex);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(11);

                    col.Item().Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(9).Column(info =>
                    {
                        info.Spacing(3);
                        info.Item().Text($"Bên A (Bên bán / Chủ nợ): {orgName}").Bold().FontSize(9);
                        info.Item().Text($"Bên B (Đối tác đối chiếu): {partnerPartyName}").Bold().FontSize(9);
                        if (focusStmt != null)
                            info.Item().Text($"Trạng thái bảng đối soát: {Ui.Stmt(focusStmt.Status).text}" +
                                (!string.IsNullOrWhiteSpace(focusStmt.DisputeNote) ? $" — Ghi chú: {focusStmt.DisputeNote}" : "")).FontSize(8.5f);
                    });

                    col.Item().Row(row =>
                    {
                        row.Spacing(8);
                        SummaryCard(row.RelativeItem(), "Dư nợ đầu kỳ", $"{totalOpening:N0} đ");
                        SummaryCard(row.RelativeItem(), "Phát sinh Nợ (Hóa đơn)", $"{totalDebit:N0} đ");
                        SummaryCard(row.RelativeItem(), "Phát sinh Có (Thanh toán)", $"{totalCredit:N0} đ");
                        SummaryCard(row.RelativeItem(), "Số dư cuối kỳ", $"{totalClosing:N0} đ", highlight: true);
                    });

                    if (focusStmt != null || focusPartner != null)
                    {
                        col.Item().Text($"1. Chi tiết Chứng từ & Khớp lệnh Sao kê ({focusLines.Count} bút toán)").Bold().FontSize(10).FontColor(TealHex);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(30);
                                c.ConstantColumn(68);
                                c.ConstantColumn(84);
                                c.ConstantColumn(68);
                                c.ConstantColumn(90);
                                c.RelativeColumn(1.8f);
                            });
                            table.Header(h =>
                            {
                                PdfHeaderCell(h, "STT");
                                PdfHeaderCell(h, "Ngày CT");
                                PdfHeaderCell(h, "Số chứng từ");
                                PdfHeaderCell(h, "Nghiệp vụ");
                                PdfHeaderCell(h, "Số tiền (VNĐ)", true);
                                PdfHeaderCell(h, "Diễn giải / Trạng thái");
                            });
                            for (int i = 0; i < focusLines.Count; i++)
                            {
                                var l = focusLines[i];
                                var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                                PdfBodyCell(table, (i + 1).ToString(), bg);
                                PdfBodyCell(table, l.EntryDate.ToString("dd/MM/yyyy"), bg);
                                PdfBodyCell(table, l.DocNo, bg, false, true);
                                PdfBodyCell(table, Ui.Ledger(l.Type), bg);
                                PdfBodyCell(table, $"{l.Amount:N0}", bg, true);
                                PdfBodyCell(table, $"{l.Note ?? "—"} {(l.StatementId.HasValue ? "[Đã khớp]" : "[Chưa khớp]")}", bg);
                            }
                        });
                    }
                    else
                    {
                        col.Item().Text($"1. Tổng hợp Công nợ & Tuổi nợ theo Đối tác ({balances.Count} đối tác)").Bold().FontSize(10).FontColor(TealHex);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(58);
                                c.RelativeColumn(1.8f);
                                c.ConstantColumn(78);
                                c.ConstantColumn(78);
                                c.ConstantColumn(78);
                                c.ConstantColumn(78);
                            });
                            table.Header(h =>
                            {
                                PdfHeaderCell(h, "Mã ĐT");
                                PdfHeaderCell(h, "Tên đối tác");
                                PdfHeaderCell(h, "Đầu kỳ", true);
                                PdfHeaderCell(h, "Dư cuối kỳ", true);
                                PdfHeaderCell(h, "Trong hạn", true);
                                PdfHeaderCell(h, "Quá hạn", true);
                            });
                            for (int i = 0; i < balances.Count; i++)
                            {
                                var b = balances[i];
                                var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                                PdfBodyCell(table, b.Partner.Code, bg);
                                PdfBodyCell(table, b.Partner.Name, bg, false, true);
                                PdfBodyCell(table, $"{b.Partner.OpeningBalance:N0}", bg, true);
                                PdfBodyCell(table, $"{b.Balance:N0}", bg, true, true);
                                PdfBodyCell(table, $"{b.Aging.Current:N0}", bg, true);
                                PdfBodyCell(table, $"{b.Overdue:N0}", bg, true);
                            }
                        });

                        col.Item().Text($"2. Bảng đối soát định kỳ & Khoản lệch cần xử lý ({statements.Count} bảng)").Bold().FontSize(10).FontColor(TealHex);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(86);
                                c.RelativeColumn(1.6f);
                                c.ConstantColumn(94);
                                c.ConstantColumn(76);
                                c.ConstantColumn(68);
                                c.RelativeColumn(1.3f);
                            });
                            table.Header(h =>
                            {
                                PdfHeaderCell(h, "Số bảng");
                                PdfHeaderCell(h, "Đối tác");
                                PdfHeaderCell(h, "Kỳ đối soát");
                                PdfHeaderCell(h, "Dư cuối kỳ", true);
                                PdfHeaderCell(h, "Trạng thái");
                                PdfHeaderCell(h, "Ghi chú / Lệch");
                            });
                            for (int i = 0; i < statements.Count; i++)
                            {
                                var s = statements[i];
                                var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                                PdfBodyCell(table, s.No, bg, false, true);
                                PdfBodyCell(table, s.Partner?.Name ?? "—", bg);
                                PdfBodyCell(table, $"{s.FromDate:dd/MM}–{s.ToDate:dd/MM/yy}", bg);
                                PdfBodyCell(table, $"{s.ClosingBalance:N0}", bg, true);
                                PdfBodyCell(table, Ui.Stmt(s.Status).text, bg);
                                PdfBodyCell(table, s.DisputeNote ?? (s.ConfirmedAt != null ? "Đã khớp" : "Chờ xác nhận"), bg);
                            }
                        });
                    }

                    // Khung ký xác nhận hai bên chuẩn kế toán
                    col.Item().PaddingTop(8).Text("XÁC NHẬN CỦA HAI BÊN").Bold().FontSize(10).FontColor(TealHex);
                    col.Item().Row(row =>
                    {
                        row.Spacing(14);
                        SignatureBox(row.RelativeItem(), "ĐẠI DIỆN BÊN A (ĐƠN VỊ LẬP)", orgName, "Kế toán trưởng / Giám đốc");
                        SignatureBox(row.RelativeItem(), "ĐẠI DIỆN BÊN B (ĐỐI TÁC)", focusPartner?.Name ?? "Đại diện Đối tác / Đại lý", "Kế toán công nợ / Giám đốc");
                    });
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text($"MiniReconcile · Biên bản kế toán chuẩn · {docNo}").FontSize(8).FontColor(Colors.Grey.Darken1);
                    row.RelativeItem().AlignRight().Text(x =>
                    {
                        x.Span("Trang ").FontSize(8);
                        x.CurrentPageNumber().FontSize(8);
                        x.Span(" / ").FontSize(8);
                        x.TotalPages().FontSize(8);
                    });
                });
            });
        });

        return doc.GeneratePdf();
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
            ws.Column(i + 1).Width = widths[i];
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

    private static void SummaryCard(IContainer container, string label, string value, bool highlight = false)
    {
        container.Border(highlight ? 1.5f : 1f).BorderColor(highlight ? TealHex : "#CBD5E1")
            .Background(highlight ? "#F0FDFA" : "#F8FAFC").Padding(8).Column(c =>
            {
                c.Item().Text(label).FontSize(7.8f).FontColor(Colors.Grey.Darken2);
                c.Item().Text(value).Bold().FontSize(11).FontColor(highlight ? TealHex : "#0F172A");
            });
    }

    private static void SignatureBox(IContainer container, string title, string party, string role)
    {
        container.Border(1).BorderColor("#94A3B8").Padding(10).Column(c =>
        {
            c.Item().AlignCenter().Text(title).Bold().FontSize(9).FontColor(TealHex);
            c.Item().AlignCenter().Text(party).Bold().FontSize(8.5f);
            c.Item().AlignCenter().Text("(Ký, ghi rõ họ tên và đóng dấu)").Italic().FontSize(7.8f).FontColor(Colors.Grey.Darken1);
            c.Item().PaddingTop(46).AlignCenter().Text(role).FontSize(8).FontColor(Colors.Grey.Darken2);
        });
    }

    private static void PdfHeaderCell(TableCellDescriptor h, string text, bool right = false)
    {
        var cell = h.Cell().Background(TealHex).PaddingVertical(5).PaddingHorizontal(6);
        var txt = right ? cell.AlignRight().Text(text) : cell.Text(text);
        txt.Bold().FontSize(8.2f).FontColor(Colors.White);
    }

    private static void PdfBodyCell(TableDescriptor t, string text, string bg, bool right = false, bool bold = false)
    {
        var cell = t.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(3.5f).PaddingHorizontal(6);
        var txt = right ? cell.AlignRight().Text(text) : cell.Text(text);
        txt.FontSize(8.2f);
        if (bold) txt.Bold();
    }
}
