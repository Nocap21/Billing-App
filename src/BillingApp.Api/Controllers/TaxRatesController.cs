using BillingApp.Core.Common;
using BillingApp.Core.Constants;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Api.Controllers;

[ApiController]
[Route("api/tax-rates")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.BillingStaff}")]
public class TaxRatesController : ApiControllerBase
{
    private readonly ITaxRateService _taxRateService;

    public TaxRatesController(ITaxRateService taxRateService)
    {
        _taxRateService = taxRateService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<TaxRateDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<TaxRateDto>>> GetAll([FromQuery] ListQuery query)
    {
        return Ok(await _taxRateService.GetPagedAsync(query));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TaxRateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        return FromServiceResult(await _taxRateService.GetByIdAsync(id));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(TaxRateDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateTaxRateDto request)
    {
        var result = await _taxRateService.CreateAsync(request);
        return FromServiceResult(result, nameof(GetById), new { id = result.Data?.Id });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(TaxRateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTaxRateDto request)
    {
        return FromServiceResult(await _taxRateService.UpdateAsync(id, request));
    }

    [HttpPost("{id:int}/activate")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(TaxRateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(int id)
    {
        return FromServiceResult(await _taxRateService.ActivateAsync(id));
    }

    [HttpPost("{id:int}/deactivate")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(TaxRateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(int id)
    {
        return FromServiceResult(await _taxRateService.DeactivateAsync(id));
    }
}
