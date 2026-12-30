using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class CustomerRepository : ICustomerRepository
{
    private readonly BillingDbContext _dbContext;

    public CustomerRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Customer> Items, int TotalCount)> GetPagedAsync(
        string? search,
        int page,
        int pageSize,
        bool? isActive)
    {
        var query = _dbContext.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                  x.Name.Contains(term) ||
                 (x.Phone != null && x.Phone.Contains(term)) ||
                 (x.Gstin != null && x.Gstin.Contains(term)));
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

    public Task<Customer?> GetByIdAsync(int id)
        => _dbContext.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);

    public Task<Customer?> GetByIdForUpdateAsync(int id)
        => _dbContext.Customers.FirstOrDefaultAsync(x => x.Id == id);

    public async Task AddAsync(Customer customer)
    {
        _dbContext.Customers.Add(customer);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Customer '{customer.Name}' already exists.");
    }

    public async Task UpdateAsync(Customer customer)
    {
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Customer '{customer.Name}' already exists.");
    }
}
