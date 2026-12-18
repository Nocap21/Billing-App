using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface IPurchaseRepository
{
    Task<(IReadOnlyList<Purchase> Items, int TotalCount)> GetPagedAsync(
        string? search,
        PurchaseStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize);

    Task<Purchase?> GetByIdAsync(int id);
    Task<Purchase?> GetByIdForUpdateAsync(int id);
    Task AddAsync(Purchase purchase);
    Task UpdateAsync(Purchase purchase, byte[] expectedRowVersion);
    Task DeleteAsync(Purchase purchase);
    void SetOriginalRowVersion(Purchase purchase, byte[] expectedRowVersion);
}
