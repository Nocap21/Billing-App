using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface IAuditLogRepository
{
    void Add(AuditLog entry);
}
