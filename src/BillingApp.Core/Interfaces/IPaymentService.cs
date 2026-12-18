using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Invoices;

namespace BillingApp.Core.Interfaces;

public interface IPaymentService
{
    Task<ServiceResult<IReadOnlyList<PaymentDto>>> GetByInvoiceIdAsync(int invoiceId);
    Task<ServiceResult<PaymentDto>> AddPaymentAsync(int invoiceId, CreatePaymentDto request, string userId);
    Task<ServiceResult<PaymentDto>> ReversePaymentAsync(int invoiceId, int paymentId, ReversePaymentDto request, string userId);
}
