using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class PaymentRepository : IPaymentRepository
{
    private readonly BillingDbContext _dbContext;

    public PaymentRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<Payment>> GetByInvoiceIdAsync(int invoiceId)
        => await _dbContext.Payments
            .AsNoTracking()
            .Where(x => x.InvoiceId == invoiceId)
            .OrderByDescending(x => x.PaymentDate)
            .ThenByDescending(x => x.Id)
            .ToListAsync();

    public Task<Payment?> GetByIdForUpdateAsync(int id)
        => _dbContext.Payments
            .FirstOrDefaultAsync(x => x.Id == id);

    public void Add(Payment payment)
    {
        _dbContext.Payments.Add(payment);
    }

    public void SetOriginalRowVersion(Payment payment, byte[] expectedRowVersion)
    {
        _dbContext.Entry(payment).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
    }
}
