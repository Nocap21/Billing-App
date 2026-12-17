using BillingApp.Core.Common;
using BillingApp.Core.Constants;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Api.Controllers;

[ApiController]
[Route("api/suppliers")]
[Authorize(Roles = AppRoles.Admin)]
public class SuppliersController : ApiControllerBase
{
    private readonly ISupplierService _supplierService;

    public SuppliersController(ISupplierService supplierService)
    {
        _supplierService = supplierService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<SupplierDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<SupplierDto>>> GetAll([FromQuery] ListQuery query)
    {
        return Ok(await _supplierService.GetPagedAsync(query));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(SupplierDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        return FromServiceResult(await _supplierService.GetByIdAsync(id));
    }

    [HttpPost]
    [ProducesResponseType(typeof(SupplierDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateSupplierDto request)
    {
        var result = await _supplierService.CreateAsync(request);
        return FromServiceResult(result, nameof(GetById), new { id = result.Data?.Id });
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(SupplierDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSupplierDto request)
    {
        return FromServiceResult(await _supplierService.UpdateAsync(id, request));
    }

    [HttpPost("{id:int}/activate")]
    [ProducesResponseType(typeof(SupplierDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(int id)
    {
        return FromServiceResult(await _supplierService.ActivateAsync(id));
    }

    [HttpPost("{id:int}/deactivate")]
    [ProducesResponseType(typeof(SupplierDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(int id)
    {
        return FromServiceResult(await _supplierService.DeactivateAsync(id));
    }
}
