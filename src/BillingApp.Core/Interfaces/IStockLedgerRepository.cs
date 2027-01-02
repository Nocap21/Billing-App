using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface IStockLedgerRepository
{
    Task<(IReadOnlyList<StockLedger> Items, int TotalCount)> GetPagedAsync(
        int? itemId,
        StockMovementType? movementType,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize);

    void AddRange(IEnumerable<StockLedger> entries);
}
