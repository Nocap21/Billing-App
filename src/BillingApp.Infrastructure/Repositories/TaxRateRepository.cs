using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class TaxRateRepository : ITaxRateRepository
{
    private readonly BillingDbContext _dbContext;

    public TaxRateRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<TaxRate> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive)
    {
        var query = _dbContext.TaxRates.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Name.Contains(term));
        }

        if (isActive.HasValue)
        {
            query = query.Where(x => x.IsActive == isActive.Value);
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderBy(x => x.RatePercent)
            .ThenBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<TaxRate?> GetByIdAsync(int id)
        => _dbContext.TaxRates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);

    public Task<TaxRate?> GetByIdForUpdateAsync(int id)
        => _dbContext.TaxRates.FirstOrDefaultAsync(x => x.Id == id);

    public Task<bool> ExistsByNameAsync(string name, int? excludeId = null)
    {
        var normalized = name.Trim().ToLower();
        return _dbContext.TaxRates.AsNoTracking().AnyAsync(x =>
            x.Name.ToLower() == normalized && (!excludeId.HasValue || x.Id != excludeId.Value));
    }

    public async Task AddAsync(TaxRate taxRate)
    {
        _dbContext.TaxRates.Add(taxRate);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Tax rate '{taxRate.Name}' already exists.");
    }

    public async Task UpdateAsync(TaxRate taxRate)
    {
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Tax rate '{taxRate.Name}' already exists.");
    }
}
