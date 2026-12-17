namespace BillingApp.Core.Common;

public enum ServiceStatus
{
    Ok,
    Created,
    BadRequest,
    NotFound,
    Conflict
}

public class ServiceResult<T>
{
    public ServiceStatus Status { get; }
    public T? Data { get; }
    public string? ErrorTitle { get; }
    public string? ErrorDetail { get; }
    public Dictionary<string, string[]>? ValidationErrors { get; }

    private ServiceResult(
        ServiceStatus status,
        T? data = default,
        string? errorTitle = null,
        string? errorDetail = null,
        Dictionary<string, string[]>? validationErrors = null)
    {
        Status = status;
        Data = data;
        ErrorTitle = errorTitle;
        ErrorDetail = errorDetail;
        ValidationErrors = validationErrors;
    }

    public bool IsSuccess => Status is ServiceStatus.Ok or ServiceStatus.Created;

    public static ServiceResult<T> Ok(T data) => new(ServiceStatus.Ok, data);

    public static ServiceResult<T> Created(T data) => new(ServiceStatus.Created, data);

    public static ServiceResult<T> BadRequest(
        string detail,
        Dictionary<string, string[]>? validationErrors = null) =>
        new(ServiceStatus.BadRequest, errorTitle: "Validation failed.", errorDetail: detail, validationErrors: validationErrors);

    public static ServiceResult<T> NotFound(string detail) =>
        new(ServiceStatus.NotFound, errorTitle: "Resource not found.", errorDetail: detail);

    public static ServiceResult<T> Conflict(string detail) =>
        new(ServiceStatus.Conflict, errorTitle: "Conflict.", errorDetail: detail);
}
