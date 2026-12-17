using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class BusinessProfileRepository : IBusinessProfileRepository
{
    private readonly BillingDbContext _dbContext;

    public BusinessProfileRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<BusinessProfile?> GetAsync()
        => _dbContext.BusinessProfiles.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync();

    public Task<BusinessProfile?> GetForUpdateAsync()
        => _dbContext.BusinessProfiles.OrderBy(x => x.Id).FirstOrDefaultAsync();

    public async Task AddAsync(BusinessProfile profile)
    {
        _dbContext.BusinessProfiles.Add(profile);
        await _dbContext.SaveChangesAsync();
    }

    public async Task UpdateAsync(BusinessProfile profile)
    {
        await _dbContext.SaveChangesAsync();
    }
}
