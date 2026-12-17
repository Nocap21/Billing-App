using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Core.Interfaces;

public interface ICustomerService
{
    Task<PagedResultDto<CustomerDto>> GetPagedAsync(ListQuery query);
    Task<ServiceResult<CustomerDto>> GetByIdAsync(int id);
    Task<ServiceResult<CustomerDto>> CreateAsync(CreateCustomerDto request);
    Task<ServiceResult<CustomerDto>> UpdateAsync(int id, UpdateCustomerDto request);
    Task<ServiceResult<CustomerDto>> ActivateAsync(int id);
    Task<ServiceResult<CustomerDto>> DeactivateAsync(int id);
}
