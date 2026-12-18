using BillingApp.Core.Entities;

namespace BillingApp.Core.Interfaces;

public interface IInvoiceRepository
{
    Task<(IReadOnlyList<Invoice> Items, int TotalCount)> GetPagedAsync(
        string? search,
        InvoiceStatus? status,
        InvoicePaymentStatus? paymentStatus,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize);

    Task<Invoice?> GetByIdAsync(int id);
    Task<Invoice?> GetByIdForUpdateAsync(int id);
    Task<Invoice?> GetByIdempotencyKeyAsync(string idempotencyKey);
    Task AddAsync(Invoice invoice);
    Task UpdateAsync(Invoice invoice, byte[] expectedRowVersion);
    Task DeleteAsync(Invoice invoice);
    void SetOriginalRowVersion(Invoice invoice, byte[] expectedRowVersion);
}
