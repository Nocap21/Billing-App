using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Exports;

namespace BillingApp.Core.Interfaces;

public interface IInvoicePdfService
{
    Task<ServiceResult<ExportFileResult>> GenerateInvoicePdfAsync(int invoiceId);
}
