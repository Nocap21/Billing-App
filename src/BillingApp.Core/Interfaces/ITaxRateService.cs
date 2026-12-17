using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Core.Interfaces;

public interface ITaxRateService
{
    Task<PagedResultDto<TaxRateDto>> GetPagedAsync(ListQuery query);
    Task<ServiceResult<TaxRateDto>> GetByIdAsync(int id);
    Task<ServiceResult<TaxRateDto>> CreateAsync(CreateTaxRateDto request);
    Task<ServiceResult<TaxRateDto>> UpdateAsync(int id, UpdateTaxRateDto request);
    Task<ServiceResult<TaxRateDto>> ActivateAsync(int id);
    Task<ServiceResult<TaxRateDto>> DeactivateAsync(int id);
}
