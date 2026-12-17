using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Core.Interfaces;

public interface ISupplierService
{
    Task<PagedResultDto<SupplierDto>> GetPagedAsync(ListQuery query);
    Task<ServiceResult<SupplierDto>> GetByIdAsync(int id);
    Task<ServiceResult<SupplierDto>> CreateAsync(CreateSupplierDto request);
    Task<ServiceResult<SupplierDto>> UpdateAsync(int id, UpdateSupplierDto request);
    Task<ServiceResult<SupplierDto>> ActivateAsync(int id);
    Task<ServiceResult<SupplierDto>> DeactivateAsync(int id);
}
