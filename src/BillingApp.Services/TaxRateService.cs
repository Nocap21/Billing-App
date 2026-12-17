using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class TaxRateService : ITaxRateService
{
    private readonly ITaxRateRepository _repository;

    public TaxRateService(ITaxRateRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResultDto<TaxRateDto>> GetPagedAsync(ListQuery query)
    {
        var (search, page, pageSize, isActive) = query.Normalize();
        var (items, totalCount) = await _repository.GetPagedAsync(search, page, pageSize, isActive);

        return new PagedResultDto<TaxRateDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ServiceResult<TaxRateDto>> GetByIdAsync(int id)
    {
        var taxRate = await _repository.GetByIdAsync(id);
        return taxRate is null
            ? ServiceResult<TaxRateDto>.NotFound($"Tax rate {id} was not found.")
            : ServiceResult<TaxRateDto>.Ok(MapToDto(taxRate));
    }

    public async Task<ServiceResult<TaxRateDto>> CreateAsync(CreateTaxRateDto request)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<TaxRateDto>.BadRequest("Tax rate name is required.");
        }

        if (request.RatePercent < 0m || request.RatePercent > 100m)
        {
            return ServiceResult<TaxRateDto>.BadRequest("RatePercent must be between 0 and 100.");
        }

        if (await _repository.ExistsByNameAsync(name))
        {
            return ServiceResult<TaxRateDto>.Conflict($"Tax rate '{name}' already exists.");
        }

        var now = DateTime.UtcNow;
        var taxRate = new TaxRate
        {
            Name = name,
            RatePercent = decimal.Round(request.RatePercent, 2, MidpointRounding.AwayFromZero),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        try
        {
            await _repository.AddAsync(taxRate);
            return ServiceResult<TaxRateDto>.Created(MapToDto(taxRate));
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<TaxRateDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<TaxRateDto>> UpdateAsync(int id, UpdateTaxRateDto request)
    {
        var taxRate = await _repository.GetByIdForUpdateAsync(id);
        if (taxRate is null)
        {
            return ServiceResult<TaxRateDto>.NotFound($"Tax rate {id} was not found.");
        }

        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<TaxRateDto>.BadRequest("Tax rate name is required.");
        }

        if (await _repository.ExistsByNameAsync(name, id))
        {
            return ServiceResult<TaxRateDto>.Conflict($"Tax rate '{name}' already exists.");
        }

        // RatePercent cannot be edited; only Name is updated.
        taxRate.Name = name;
        taxRate.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _repository.UpdateAsync(taxRate);
            return ServiceResult<TaxRateDto>.Ok(MapToDto(taxRate));
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<TaxRateDto>.Conflict(ex.Message);
        }
    }

    public Task<ServiceResult<TaxRateDto>> ActivateAsync(int id) => SetActiveAsync(id, true);

    public Task<ServiceResult<TaxRateDto>> DeactivateAsync(int id) => SetActiveAsync(id, false);

    private async Task<ServiceResult<TaxRateDto>> SetActiveAsync(int id, bool isActive)
    {
        var taxRate = await _repository.GetByIdForUpdateAsync(id);
        if (taxRate is null)
        {
            return ServiceResult<TaxRateDto>.NotFound($"Tax rate {id} was not found.");
        }

        taxRate.IsActive = isActive;
        taxRate.UpdatedAtUtc = DateTime.UtcNow;
        await _repository.UpdateAsync(taxRate);
        return ServiceResult<TaxRateDto>.Ok(MapToDto(taxRate));
    }

    private static TaxRateDto MapToDto(TaxRate taxRate) => new()
    {
        Id = taxRate.Id,
        Name = taxRate.Name,
        RatePercent = taxRate.RatePercent,
        IsActive = taxRate.IsActive,
        CreatedAtUtc = taxRate.CreatedAtUtc,
        UpdatedAtUtc = taxRate.UpdatedAtUtc
    };
}
