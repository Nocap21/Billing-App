using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface ITaxRateRepository
{
    Task<(IReadOnlyList<TaxRate> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive);

    Task<TaxRate?> GetByIdAsync(int id);
    Task<TaxRate?> GetByIdForUpdateAsync(int id);
    Task<bool> ExistsByNameAsync(string name, int? excludeId = null);
    Task AddAsync(TaxRate taxRate);
    Task UpdateAsync(TaxRate taxRate);
}
