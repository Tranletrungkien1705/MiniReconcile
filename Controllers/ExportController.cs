using Microsoft.AspNetCore.Mvc;
using MiniReconcile.Services;

namespace MiniReconcile.Controllers;

[ApiController]
[Route("api/v1/export")]
public class ExportController(IReconExportService exportSvc) : ControllerBase
{
    [HttpGet("reconcile.xlsx")]
    public async Task<IActionResult> ExportExcel()
    {
        var bytes = await exportSvc.ExportExcelAsync();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"MiniReconcile-DoiSoat-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("reconcile.pdf")]
    public async Task<IActionResult> ExportPdf([FromQuery] int? statementId = null, [FromQuery] int? partnerId = null)
    {
        var bytes = await exportSvc.ExportPdfAsync(statementId, partnerId);
        return File(bytes, "application/pdf", $"MiniReconcile-BienBan-{DateTime.Today:yyyyMMdd}.pdf");
    }
}
