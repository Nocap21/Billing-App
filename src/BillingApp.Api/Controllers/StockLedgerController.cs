using BillingApp.Core.Common;
using BillingApp.Core.Constants;
using BillingApp.Core.DTOs.Stock;
using BillingApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Api.Controllers;

[ApiController]
[Route("api/stock-ledger")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.BillingStaff}")]
public class StockLedgerController : ApiControllerBase
{
    private readonly IStockLedgerService _stockLedgerService;

    public StockLedgerController(IStockLedgerService stockLedgerService)
    {
        _stockLedgerService = stockLedgerService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<StockLedgerDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<StockLedgerDto>>> GetAll([FromQuery] StockLedgerListQuery query)
    {
        return Ok(await _stockLedgerService.GetPagedAsync(query));
    }
}
