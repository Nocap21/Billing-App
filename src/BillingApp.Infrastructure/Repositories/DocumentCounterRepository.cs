using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class DocumentCounterRepository : IDocumentCounterRepository
{
    private readonly BillingDbContext _dbContext;

    public DocumentCounterRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> GetNextNumberAsync(string name, string financialYear)
    {
        var counter = await _dbContext.DocumentCounters
            .FirstOrDefaultAsync(x => x.Name == name && x.FinancialYear == financialYear);

        if (counter is null)
        {
            counter = new DocumentCounter
            {
                Name = name,
                FinancialYear = financialYear,
                LastNumber = 1
            };
            _dbContext.DocumentCounters.Add(counter);
            return 1;
        }

        counter.LastNumber += 1;
        return counter.LastNumber;
    }
}
