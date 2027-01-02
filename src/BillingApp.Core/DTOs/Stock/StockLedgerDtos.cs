using BillingApp.Core.Common;

namespace BillingApp.Core.DTOs.Stock;

public class StockLedgerListQuery
{
    public int? ItemId { get; set; }
    public string? MovementType { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = ListQuery.DefaultPage;
    public int PageSize { get; set; } = ListQuery.DefaultPageSize;

    public (int? ItemId, string? MovementType, DateTime? FromDate, DateTime? ToDate, int Page, int PageSize) Normalize()
    {
        var normalizedMovementType = string.IsNullOrWhiteSpace(MovementType) ? null : MovementType.Trim();
        var normalizedPage = Page < 1 ? ListQuery.DefaultPage : Page;
        var normalizedPageSize = PageSize < 1
            ? ListQuery.DefaultPageSize
            : Math.Min(PageSize, ListQuery.MaxPageSize);

        return (ItemId, normalizedMovementType, FromDate, ToDate, normalizedPage, normalizedPageSize);
    }
}

public class StockLedgerDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string MovementType { get; set; } = string.Empty;
    public int QuantityChange { get; set; }
    public int BalanceAfter { get; set; }
    public string ReferenceType { get; set; } = string.Empty;
    public int ReferenceId { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
