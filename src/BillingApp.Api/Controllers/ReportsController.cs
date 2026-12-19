using BillingApp.Core.Common;
using BillingApp.Core.Constants;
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

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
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
}
