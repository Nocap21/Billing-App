using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Core.Interfaces;

public interface IItemService
{
    Task<PagedResultDto<ItemDto>> GetPagedAsync(ListQuery query);
    Task<ServiceResult<ItemDto>> GetByIdAsync(int id);
    Task<ServiceResult<ItemDto>> CreateAsync(CreateItemDto request);
    Task<ServiceResult<ItemDto>> UpdateAsync(int id, UpdateItemDto request);
    Task<ServiceResult<ItemDto>> ActivateAsync(int id, RowVersionRequestDto request);
    Task<ServiceResult<ItemDto>> DeactivateAsync(int id, RowVersionRequestDto request);
}
