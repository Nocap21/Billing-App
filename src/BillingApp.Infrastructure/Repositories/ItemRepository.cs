using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class ItemRepository : IItemRepository
{
    private readonly BillingDbContext _dbContext;

    public ItemRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Item> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive)
    {
        var query = _dbContext.Items
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.TaxRate)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                x.Code.Contains(term) ||
                x.Name.Contains(term) ||
                (x.HsnCode != null && x.HsnCode.Contains(term)));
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

    public Task<Item?> GetByIdAsync(int id)
        => _dbContext.Items
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.TaxRate)
            .FirstOrDefaultAsync(x => x.Id == id);

    public Task<Item?> GetByIdForUpdateAsync(int id)
        => _dbContext.Items
            .Include(x => x.Category)
            .Include(x => x.TaxRate)
            .FirstOrDefaultAsync(x => x.Id == id);

    public async Task<IReadOnlyList<Item>> GetByIdsForUpdateAsync(IEnumerable<int> ids)
    {
        var idList = ids.Distinct().ToList();
        return await _dbContext.Items
            .Include(x => x.Category)
            .Include(x => x.TaxRate)
            .Where(x => idList.Contains(x.Id))
            .ToListAsync();
    }

    public Task<bool> ExistsByCodeAsync(string code, int? excludeId = null)
    {
        var normalized = code.Trim().ToLower();
        return _dbContext.Items.AsNoTracking().AnyAsync(x =>
            x.Code.ToLower() == normalized && (!excludeId.HasValue || x.Id != excludeId.Value));
    }

    public async Task AddAsync(Item item)
    {
        _dbContext.Items.Add(item);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Item code '{item.Code}' already exists.");
    }

    public async Task UpdateAsync(Item item, byte[] expectedRowVersion)
    {
        _dbContext.Entry(item).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Item code '{item.Code}' already exists.",
            "The item was modified by another user. Please refresh and try again.");
    }

    public void SetOriginalRowVersion(Item item, byte[] expectedRowVersion)
    {
        _dbContext.Entry(item).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
    }
}
