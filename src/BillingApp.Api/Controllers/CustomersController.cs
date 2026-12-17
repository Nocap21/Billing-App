using BillingApp.Core.Common;
using BillingApp.Core.Constants;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.BillingStaff}")]
public class CustomersController : ApiControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomersController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<CustomerDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<CustomerDto>>> GetAll([FromQuery] ListQuery query)
    {
        return Ok(await _customerService.GetPagedAsync(query));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        return FromServiceResult(await _customerService.GetByIdAsync(id));
    }

    [HttpPost]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateCustomerDto request)
    {
        var result = await _customerService.CreateAsync(request);
        return FromServiceResult(result, nameof(GetById), new { id = result.Data?.Id });
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCustomerDto request)
    {
        return FromServiceResult(await _customerService.UpdateAsync(id, request));
    }

    [HttpPost("{id:int}/activate")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Activate(int id)
    {
        return FromServiceResult(await _customerService.ActivateAsync(id));
    }

    [HttpPost("{id:int}/deactivate")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(CustomerDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Deactivate(int id)
    {
        return FromServiceResult(await _customerService.DeactivateAsync(id));
    }
}
