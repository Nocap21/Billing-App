using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class SupplierRepository : ISupplierRepository
{
    private readonly BillingDbContext _dbContext;

    public SupplierRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Supplier> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive)
    {
        var query = _dbContext.Suppliers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Name.Contains(term) ||
                (x.Phone != null && x.Phone.Contains(term)) ||
                (x.Gstin != null && x.Gstin.Contains(term)));
        }

        if (isActive.HasValue)
        {
            query = query.Where(x => x.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Supplier?> GetByIdAsync(int id)
        => _dbContext.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);

    public Task<Supplier?> GetByIdForUpdateAsync(int id)
        => _dbContext.Suppliers.FirstOrDefaultAsync(x => x.Id == id);

    public async Task AddAsync(Supplier supplier)
    {
        _dbContext.Suppliers.Add(supplier);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Supplier '{supplier.Name}' already exists.");
    }

    public async Task UpdateAsync(Supplier supplier)
    {
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Supplier '{supplier.Name}' already exists.");
    }
}
