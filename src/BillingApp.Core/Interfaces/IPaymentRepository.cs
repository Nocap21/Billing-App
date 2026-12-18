using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface IPaymentRepository
{
    Task<IReadOnlyList<Payment>> GetByInvoiceIdAsync(int invoiceId);
    Task<Payment?> GetByIdForUpdateAsync(int id);
    void Add(Payment payment);
    void SetOriginalRowVersion(Payment payment, byte[] expectedRowVersion);
}
