using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;

namespace BillingApp.Infrastructure.Repositories;

public class AuditLogRepository : IAuditLogRepository
{
    private readonly BillingDbContext _dbContext;

    public AuditLogRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(AuditLog entry)
    {
        _dbContext.AuditLogs.Add(entry);
    }
}
