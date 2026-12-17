using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface ICustomerRepository
{
    Task<(IReadOnlyList<Customer> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive);

    Task<Customer?> GetByIdAsync(int id);
    Task<Customer?> GetByIdForUpdateAsync(int id);
    Task AddAsync(Customer customer);
    Task UpdateAsync(Customer customer);
}
