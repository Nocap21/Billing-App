using System.Security.Claims;
using BillingApp.Core.Common;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Api.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected string? GetCurrentUserId()
        => User.FindFirstValue("sub")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

    protected IActionResult FromServiceResult<T>(
        ServiceResult<T> result,
        string? createdActionName = null,
        object? createdRouteValues = null)
    {
        return result.Status switch
        {
            ServiceStatus.Ok => Ok(result.Data),
            ServiceStatus.Created => createdActionName is not null
                ? CreatedAtAction(createdActionName, createdRouteValues, result.Data)
                : StatusCode(StatusCodes.Status201Created, result.Data),
            ServiceStatus.BadRequest => Problem(
                title: result.ErrorTitle ?? "Validation failed.",
                detail: result.ErrorDetail,
                statusCode: StatusCodes.Status400BadRequest),
            ServiceStatus.NotFound => Problem(
                title: result.ErrorTitle ?? "Resource not found.",
                detail: result.ErrorDetail,
                statusCode: StatusCodes.Status404NotFound),
            ServiceStatus.Conflict => Problem(
                title: result.ErrorTitle ?? "Conflict.",
                detail: result.ErrorDetail,
                statusCode: StatusCodes.Status409Conflict),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
