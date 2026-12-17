using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface IBusinessProfileRepository
{
    Task<BusinessProfile?> GetAsync();
    Task<BusinessProfile?> GetForUpdateAsync();
    Task AddAsync(BusinessProfile profile);
    Task UpdateAsync(BusinessProfile profile);
}
