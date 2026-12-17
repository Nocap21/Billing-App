using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Core.Interfaces;

public interface ICategoryService
{
    Task<PagedResultDto<CategoryDto>> GetPagedAsync(ListQuery query);
    Task<ServiceResult<CategoryDto>> GetByIdAsync(int id);
    Task<ServiceResult<CategoryDto>> CreateAsync(CreateCategoryDto request);
    Task<ServiceResult<CategoryDto>> UpdateAsync(int id, UpdateCategoryDto request);
    Task<ServiceResult<CategoryDto>> ActivateAsync(int id);
    Task<ServiceResult<CategoryDto>> DeactivateAsync(int id);
}
