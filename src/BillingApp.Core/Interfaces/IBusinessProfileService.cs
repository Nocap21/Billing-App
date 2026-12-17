using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Core.Interfaces;

public interface IBusinessProfileService
{
    Task<ServiceResult<BusinessProfileDto>> GetAsync();
    Task<ServiceResult<BusinessProfileDto>> UpdateAsync(UpdateBusinessProfileDto request);
}
