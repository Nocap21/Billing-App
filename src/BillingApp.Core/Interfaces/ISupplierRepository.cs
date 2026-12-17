using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface ISupplierRepository
{
    Task<(IReadOnlyList<Supplier> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive);

    Task<Supplier?> GetByIdAsync(int id);
    Task<Supplier?> GetByIdForUpdateAsync(int id);
    Task AddAsync(Supplier supplier);
    Task UpdateAsync(Supplier supplier);
}
