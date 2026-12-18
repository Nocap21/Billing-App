using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class PurchaseRepository : IPurchaseRepository
{
    private readonly BillingDbContext _dbContext;

    public PurchaseRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Purchase> Items, int TotalCount)> GetPagedAsync(
        string? search,
        PurchaseStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize)
    {
        var query = _dbContext.Purchases
            .AsNoTracking()
            .Include(x => x.Supplier)
            .Include(x => x.Items)
            .ThenInclude(i => i.Item)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                (x.PurchaseNumber != null && x.PurchaseNumber.Contains(term)) ||
                (x.Supplier != null && x.Supplier.Name.Contains(term)) ||
                (x.SupplierInvoiceNumber != null && x.SupplierInvoiceNumber.Contains(term)));
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(x => x.PurchaseDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(x => x.PurchaseDate <= toDate.Value);
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.PurchaseDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Purchase?> GetByIdAsync(int id)
        => _dbContext.Purchases
            .AsNoTracking()
            .Include(x => x.Supplier)
            .Include(x => x.Items)
            .ThenInclude(i => i.Item)
            .FirstOrDefaultAsync(x => x.Id == id);

    public Task<Purchase?> GetByIdForUpdateAsync(int id)
        => _dbContext.Purchases
            .Include(x => x.Supplier)
            .Include(x => x.Items)
            .ThenInclude(i => i.Item)
            .FirstOrDefaultAsync(x => x.Id == id);

    public async Task AddAsync(Purchase purchase)
    {
        _dbContext.Purchases.Add(purchase);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Purchase number '{purchase.PurchaseNumber}' already exists.");
    }

    public async Task UpdateAsync(Purchase purchase, byte[] expectedRowVersion)
    {
        _dbContext.Entry(purchase).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Purchase number '{purchase.PurchaseNumber}' already exists.",
            "The purchase was modified by another user. Please refresh and try again.");
    }

    public async Task DeleteAsync(Purchase purchase)
    {
        _dbContext.Purchases.Remove(purchase);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            "Unable to delete purchase due to a conflict.",
            "The purchase was modified by another user. Please refresh and try again.");
    }

    public void SetOriginalRowVersion(Purchase purchase, byte[] expectedRowVersion)
    {
        _dbContext.Entry(purchase).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
    }
}
