using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface IItemRepository
{
    Task<(IReadOnlyList<Item> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive);

    Task<Item?> GetByIdAsync(int id);
    Task<Item?> GetByIdForUpdateAsync(int id);
    Task<IReadOnlyList<Item>> GetByIdsForUpdateAsync(IEnumerable<int> ids);
    Task<bool> ExistsByCodeAsync(string code, int? excludeId = null);
    Task AddAsync(Item item);
    Task UpdateAsync(Item item, byte[] expectedRowVersion);
    void SetOriginalRowVersion(Item item, byte[] expectedRowVersion);
}
