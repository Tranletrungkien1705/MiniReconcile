using Microsoft.AspNetCore.Mvc;
using MiniReconcile.Services;

namespace MiniReconcile.Controllers;

[ApiController]
[Route("api/v1/export")]
public class ExportController(IReconExportService exportSvc) : ControllerBase
{
    private const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string PdfMime = "application/pdf";

    [HttpGet("reconcile.xlsx")]
    public async Task<IActionResult> ExportExcel()
    {
        var bytes = await exportSvc.ExportExcelAsync();
        return File(bytes, XlsxMime, $"MiniReconcile-DoiSoat-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("reconcile.pdf")]
    public async Task<IActionResult> ExportPdf([FromQuery] int? statementId = null, [FromQuery] int? partnerId = null)
    {
        var bytes = await exportSvc.ExportPdfAsync(statementId, partnerId);
        return File(bytes, PdfMime, $"MiniReconcile-BienBan-{DateTime.Today:yyyyMMdd}.pdf");
    }

    [HttpGet("aging.xlsx")]
    public async Task<IActionResult> ExportAgingExcel()
    {
        var bytes = await exportSvc.ExportAgingExcelAsync();
        return File(bytes, XlsxMime, $"MiniReconcile-TuoiNo-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("aging.pdf")]
    public async Task<IActionResult> ExportAgingPdf()
    {
        var bytes = await exportSvc.ExportAgingPdfAsync();
        return File(bytes, PdfMime, $"MiniReconcile-TuoiNo-{DateTime.Today:yyyyMMdd}.pdf");
    }

    [HttpGet("bi.xlsx")]
    public async Task<IActionResult> ExportBiExcel()
    {
        var bytes = await exportSvc.ExportBiExcelAsync();
        return File(bytes, XlsxMime, $"MiniReconcile-BI-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("bi.pdf")]
    public async Task<IActionResult> ExportBiPdf()
    {
        var bytes = await exportSvc.ExportBiPdfAsync();
        return File(bytes, PdfMime, $"MiniReconcile-BI-{DateTime.Today:yyyyMMdd}.pdf");
    }

    [HttpPost("table.xlsx")]
    public IActionResult ExportTableExcel([FromBody] TableExportRequest req)
    {
        if (req.Headers == null || req.Headers.Count == 0)
            return BadRequest(new { error = "Cần danh sách cột Headers." });
        var bytes = exportSvc.ExportTableExcel(req);
        var fname = string.IsNullOrWhiteSpace(req.FileName) ? "minireconcile-export.xlsx" : EnsureExt(req.FileName, ".xlsx");
        return File(bytes, XlsxMime, fname);
    }

    [HttpPost("table.pdf")]
    public IActionResult ExportTablePdf([FromBody] TableExportRequest req)
    {
        if (req.Headers == null || req.Headers.Count == 0)
            return BadRequest(new { error = "Cần danh sách cột Headers." });
        var bytes = exportSvc.ExportTablePdf(req);
        var fname = string.IsNullOrWhiteSpace(req.FileName) ? "minireconcile-export.pdf" : EnsureExt(req.FileName, ".pdf");
        return File(bytes, PdfMime, fname);
    }

    private static string EnsureExt(string name, string ext)
        => name.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? name : name + ext;
}
