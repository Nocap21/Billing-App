using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.DTOs.Purchases;

namespace BillingApp.Core.Interfaces;

public interface IPurchaseService
{
    Task<PagedResultDto<PurchaseDto>> GetPagedAsync(PurchaseListQuery query);
    Task<ServiceResult<PurchaseDto>> GetByIdAsync(int id);
    Task<ServiceResult<PurchaseDto>> CreateAsync(CreatePurchaseDto request);
    Task<ServiceResult<PurchaseDto>> UpdateAsync(int id, UpdatePurchaseDto request);
    Task<ServiceResult<bool>> DeleteDraftAsync(int id);
    Task<ServiceResult<PurchaseDto>> PostAsync(int id, RowVersionRequestDto request, string userId);
    Task<ServiceResult<PurchaseDto>> CancelAsync(int id, CancelPurchaseDto request, string userId);
}
