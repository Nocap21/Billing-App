using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Invoices;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Core.Interfaces;

public interface IInvoiceService
{
    Task<PagedResultDto<InvoiceListItemDto>> GetPagedAsync(InvoiceListQuery query);
    Task<ServiceResult<InvoiceDto>> GetByIdAsync(int id);
    Task<ServiceResult<InvoiceDto>> CreateAsync(CreateInvoiceDto request);
    Task<ServiceResult<InvoiceDto>> UpdateAsync(int id, UpdateInvoiceDto request);
    Task<ServiceResult<bool>> DeleteDraftAsync(int id);
    Task<ServiceResult<InvoiceDto>> FinalizeAsync(int id, RowVersionRequestDto request, string userId);
    Task<ServiceResult<InvoiceDto>> CancelAsync(int id, CancelInvoiceDto request, string userId);
}
