using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface ICategoryRepository
{
    Task<(IReadOnlyList<Category> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive);

    Task<Category?> GetByIdAsync(int id);
    Task<Category?> GetByIdForUpdateAsync(int id);
    Task<bool> ExistsByNameAsync(string name, int? excludeId = null);
    Task AddAsync(Category category);
    Task UpdateAsync(Category category);
}
