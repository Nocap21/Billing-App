using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class StockLedgerRepository : IStockLedgerRepository
{
    private readonly BillingDbContext _dbContext;

    public StockLedgerRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<StockLedger> Items, int TotalCount)> GetPagedAsync(
        int? itemId,
        StockMovementType? movementType,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize)
    {
        var query = _dbContext.StockLedgers
            .AsNoTracking()
            .Include(x => x.Item)
            .AsQueryable();

        if (itemId.HasValue)
        {
            query = query.Where(x => x.ItemId == itemId.Value);
        }

        if (movementType.HasValue)
        {
            query = query.Where(x => x.MovementType == movementType.Value);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(x => x.CreatedAtUtc >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(x => x.CreatedAtUtc <= toDate.Value);
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public void AddRange(IEnumerable<StockLedger> entries)
    {
        _dbContext.StockLedgers.AddRange(entries);
    }
}
