using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class BusinessProfileService : IBusinessProfileService
{
    private readonly IBusinessProfileRepository _repository;

    public BusinessProfileService(IBusinessProfileRepository repository)
    {
        _repository = repository;
    }

    public async Task<ServiceResult<BusinessProfileDto>> GetAsync()
    {
        var profile = await _repository.GetAsync();
        if (profile is null)
        {
            return ServiceResult<BusinessProfileDto>.NotFound("Business profile was not found.");
        }

        return ServiceResult<BusinessProfileDto>.Ok(MapToDto(profile));
    }

    public async Task<ServiceResult<BusinessProfileDto>> UpdateAsync(UpdateBusinessProfileDto request)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<BusinessProfileDto>.BadRequest("Business name is required.");
        }

        var (isValid, normalizedGstin, normalizedStateCode, error) =
            GstinValidator.Validate(request.Gstin, request.StateCode);
        if (!isValid)
        {
            return ServiceResult<BusinessProfileDto>.BadRequest(error!);
        }

        var now = DateTime.UtcNow;
        var profile = await _repository.GetForUpdateAsync();
        if (profile is null)
        {
            profile = new BusinessProfile
            {
                Name = name,
                Gstin = normalizedGstin,
                StateCode = normalizedStateCode,
                Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim(),
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };
            await _repository.AddAsync(profile);
        }
        else
        {
            profile.Name = name;
            profile.Gstin = normalizedGstin;
            profile.StateCode = normalizedStateCode;
            profile.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
            profile.UpdatedAtUtc = now;
            await _repository.UpdateAsync(profile);
        }

        return ServiceResult<BusinessProfileDto>.Ok(MapToDto(profile));
    }

    private static BusinessProfileDto MapToDto(BusinessProfile profile) => new()
    {
        Id = profile.Id,
        Name = profile.Name,
        Gstin = profile.Gstin,
        StateCode = profile.StateCode,
        Address = profile.Address,
        CreatedAtUtc = profile.CreatedAtUtc,
        UpdatedAtUtc = profile.UpdatedAtUtc
    };
}
