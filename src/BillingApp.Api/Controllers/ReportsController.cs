using BillingApp.Core.Common;
using BillingApp.Core.Constants;
using BillingApp.Core.DTOs.Exports;
using BillingApp.Core.DTOs.Reports;
using BillingApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.BillingStaff}")]
public class ReportsController : ApiControllerBase
{
    private readonly IReportService _reportService;
    private readonly IReportExportService _reportExportService;

    public ReportsController(IReportService reportService, IReportExportService reportExportService)
    {
        _reportService = reportService;
        _reportExportService = reportExportService;
    }

    [HttpGet("sales")]
    [ProducesResponseType(typeof(SalesReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetSales([FromQuery] SalesReportQuery query)
    {
        return FromServiceResult(await _reportService.GetSalesReportAsync(query));
    }

    [HttpGet("stock")]
    [ProducesResponseType(typeof(StockReportDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<StockReportDto>> GetStock([FromQuery] StockReportQuery query)
    {
        return Ok(await _reportService.GetStockReportAsync(query));
    }

    [HttpGet("low-stock")]
    [ProducesResponseType(typeof(PagedResultDto<LowStockReportRowDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<LowStockReportRowDto>>> GetLowStock([FromQuery] LowStockReportQuery query)
    {
        return Ok(await _reportService.GetLowStockReportAsync(query));
    }

    [HttpGet("outstanding")]
    [ProducesResponseType(typeof(OutstandingReportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOutstanding([FromQuery] OutstandingReportQuery query)
    {
        return FromServiceResult(await _reportService.GetOutstandingReportAsync(query));
    }

    [HttpGet("reconciliation")]
    [ProducesResponseType(typeof(ReconciliationReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetReconciliation([FromQuery] ReconciliationReportQuery query)
    {
        return FromServiceResult(await _reportService.GetReconciliationReportAsync(query));
    }

    [HttpGet("dashboard")]
    [ProducesResponseType(typeof(DashboardDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardDto>> GetDashboard()
    {
        return Ok(await _reportService.GetDashboardAsync());
    }

    [HttpGet("sales/export")]
    [Authorize(Roles = AppRoles.Admin)]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportSales([FromQuery] SalesReportQuery query)
    {
        return ToFileOrProblem(await _reportExportService.ExportSalesReportAsync(query));
    }

    [HttpGet("stock/export")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportStock([FromQuery] StockReportQuery query)
    {
        return ToFileOrProblem(await _reportExportService.ExportStockReportAsync(query));
    }

    [HttpGet("low-stock/export")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportLowStock([FromQuery] LowStockReportQuery query)
    {
        return ToFileOrProblem(await _reportExportService.ExportLowStockReportAsync(query));
    }

    [HttpGet("outstanding/export")]
    [Produces("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportOutstanding([FromQuery] OutstandingReportQuery query)
    {
        return ToFileOrProblem(await _reportExportService.ExportOutstandingReportAsync(query));
    }

    private IActionResult ToFileOrProblem(ServiceResult<ExportFileResult> result)
    {
        if (!result.IsSuccess)
        {
            return FromServiceResult(result);
        }

        var file = result.Data!;
        return File(file.Content, file.ContentType, file.FileName);
    }
}
