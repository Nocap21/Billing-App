using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Stock;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class StockLedgerService : IStockLedgerService
{
    private readonly IStockLedgerRepository _stockLedgerRepository;

    public StockLedgerService(IStockLedgerRepository stockLedgerRepository)
    {
        _stockLedgerRepository = stockLedgerRepository;
    }

    public async Task<ServiceResult<PagedResultDto<StockLedgerDto>>> GetPagedAsync(StockLedgerListQuery query)
    {
        var (itemId, movementTypeText, fromDate, toDate, page, pageSize) = query.Normalize();

        StockMovementType? parsedMovementType = null;
        if (movementTypeText is not null && !string.Equals(movementTypeText, "All", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<StockMovementType>(movementTypeText, ignoreCase: true, out var movementTypeValue)
                || !Enum.IsDefined(movementTypeValue))
            {
                return ServiceResult<PagedResultDto<StockLedgerDto>>.BadRequest(
                    $"Invalid movement type '{movementTypeText}'.");
            }

            parsedMovementType = movementTypeValue;
        }

        DateTime? utcFrom = fromDate.HasValue
            ? DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc)
            : null;
        DateTime? utcTo = toDate.HasValue
            ? DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
            : null;

        var (items, totalCount) = await _stockLedgerRepository.GetPagedAsync(
            itemId,
            parsedMovementType,
            utcFrom,
            utcTo,
            page,
            pageSize);

        return ServiceResult<PagedResultDto<StockLedgerDto>>.Ok(new PagedResultDto<StockLedgerDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        });
    }

    private static StockLedgerDto MapToDto(StockLedger entry) => new()
    {
        Id = entry.Id,
        ItemId = entry.ItemId,
        ItemCode = entry.Item?.Code ?? string.Empty,
        ItemName = entry.Item?.Name ?? string.Empty,
        MovementType = entry.MovementType.ToString(),
        QuantityChange = entry.QuantityChange,
        BalanceAfter = entry.BalanceAfter,
        ReferenceType = entry.ReferenceType,
        ReferenceId = entry.ReferenceId,
        CreatedByUserId = entry.CreatedByUserId,
        CreatedAtUtc = entry.CreatedAtUtc
    };
}
