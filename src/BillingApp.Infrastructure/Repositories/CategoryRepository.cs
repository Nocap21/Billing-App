using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class CategoryRepository : ICategoryRepository
{
    private readonly BillingDbContext _dbContext;

    public CategoryRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Category> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive)
    {
        var query = _dbContext.Categories.AsNoTracking();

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
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Category?> GetByIdAsync(int id)
        => _dbContext.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);

    public Task<Category?> GetByIdForUpdateAsync(int id)
        => _dbContext.Categories.FirstOrDefaultAsync(x => x.Id == id);

    public Task<bool> ExistsByNameAsync(string name, int? excludeId = null)
    {
        var normalized = name.Trim().ToLower();
        return _dbContext.Categories.AsNoTracking().AnyAsync(x =>
            x.Name.ToLower() == normalized && (!excludeId.HasValue || x.Id != excludeId.Value));
    }

    public async Task AddAsync(Category category)
    {
        _dbContext.Categories.Add(category);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Category '{category.Name}' already exists.");
    }

    public async Task UpdateAsync(Category category)
    {
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Category '{category.Name}' already exists.");
    }
}
