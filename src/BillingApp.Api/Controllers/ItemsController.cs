using BillingApp.Core.Common;
using BillingApp.Core.Constants;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Api.Controllers;

[ApiController]
[Route("api/items")]
[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.BillingStaff}")]
public class ItemsController : ApiControllerBase
{
    private readonly IItemService _itemService;

    public ItemsController(IItemService itemService)
    {
        _itemService = itemService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResultDto<ItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResultDto<ItemDto>>> GetAll([FromQuery] ListQuery query)
    {
        return Ok(await _itemService.GetPagedAsync(query));
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        return FromServiceResult(await _itemService.GetByIdAsync(id));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(ItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateItemDto request)
    {
        var result = await _itemService.CreateAsync(request);
        return FromServiceResult(result, nameof(GetById), new { id = result.Data?.Id });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(ItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateItemDto request)
    {
        return FromServiceResult(await _itemService.UpdateAsync(id, request));
    }

    [HttpPost("{id:int}/activate")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(ItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Activate(int id, [FromBody] RowVersionRequestDto request)
    {
        return FromServiceResult(await _itemService.ActivateAsync(id, request));
    }

    [HttpPost("{id:int}/deactivate")]
    [Authorize(Roles = AppRoles.Admin)]
    [ProducesResponseType(typeof(ItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Deactivate(int id, [FromBody] RowVersionRequestDto request)
    {
        return FromServiceResult(await _itemService.DeactivateAsync(id, request));
    }
}
