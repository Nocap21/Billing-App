using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class SupplierService : ISupplierService
{
    private readonly ISupplierRepository _repository;

    public SupplierService(ISupplierRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResultDto<SupplierDto>> GetPagedAsync(ListQuery query)
    {
        var (search, page, pageSize, isActive) = query.Normalize();
        var (items, totalCount) = await _repository.GetPagedAsync(search, page, pageSize, isActive);

        return new PagedResultDto<SupplierDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ServiceResult<SupplierDto>> GetByIdAsync(int id)
    {
        var supplier = await _repository.GetByIdAsync(id);
        return supplier is null
            ? ServiceResult<SupplierDto>.NotFound($"Supplier {id} was not found.")
            : ServiceResult<SupplierDto>.Ok(MapToDto(supplier));
    }

    public async Task<ServiceResult<SupplierDto>> CreateAsync(CreateSupplierDto request)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<SupplierDto>.BadRequest("Supplier name is required.");
        }

        var (isValid, normalizedGstin, normalizedStateCode, error) =
            GstinValidator.Validate(request.Gstin, request.StateCode);
        if (!isValid)
        {
            return ServiceResult<SupplierDto>.BadRequest(error!);
        }

        var now = DateTime.UtcNow;
        var supplier = new Supplier
        {
            Name = name,
            Phone = TrimOrNull(request.Phone),
            Email = TrimOrNull(request.Email),
            Address = TrimOrNull(request.Address),
            Gstin = normalizedGstin,
            StateCode = normalizedStateCode,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        await _repository.AddAsync(supplier);
        return ServiceResult<SupplierDto>.Created(MapToDto(supplier));
    }

    public async Task<ServiceResult<SupplierDto>> UpdateAsync(int id, UpdateSupplierDto request)
    {
        var supplier = await _repository.GetByIdForUpdateAsync(id);
        if (supplier is null)
        {
            return ServiceResult<SupplierDto>.NotFound($"Supplier {id} was not found.");
        }

        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<SupplierDto>.BadRequest("Supplier name is required.");
        }

        var (isValid, normalizedGstin, normalizedStateCode, error) =
            GstinValidator.Validate(request.Gstin, request.StateCode);
        if (!isValid)
        {
            return ServiceResult<SupplierDto>.BadRequest(error!);
        }

        supplier.Name = name;
        supplier.Phone = TrimOrNull(request.Phone);
        supplier.Email = TrimOrNull(request.Email);
        supplier.Address = TrimOrNull(request.Address);
        supplier.Gstin = normalizedGstin;
        supplier.StateCode = normalizedStateCode;
        supplier.UpdatedAtUtc = DateTime.UtcNow;

        await _repository.UpdateAsync(supplier);
        return ServiceResult<SupplierDto>.Ok(MapToDto(supplier));
    }

    public Task<ServiceResult<SupplierDto>> ActivateAsync(int id) => SetActiveAsync(id, true);

    public Task<ServiceResult<SupplierDto>> DeactivateAsync(int id) => SetActiveAsync(id, false);

    private async Task<ServiceResult<SupplierDto>> SetActiveAsync(int id, bool isActive)
    {
        var supplier = await _repository.GetByIdForUpdateAsync(id);
        if (supplier is null)
        {
            return ServiceResult<SupplierDto>.NotFound($"Supplier {id} was not found.");
        }

        supplier.IsActive = isActive;
        supplier.UpdatedAtUtc = DateTime.UtcNow;
        await _repository.UpdateAsync(supplier);
        return ServiceResult<SupplierDto>.Ok(MapToDto(supplier));
    }

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static SupplierDto MapToDto(Supplier supplier) => new()
    {
        Id = supplier.Id,
        Name = supplier.Name,
        Phone = supplier.Phone,
        Email = supplier.Email,
        Address = supplier.Address,
        Gstin = supplier.Gstin,
        StateCode = supplier.StateCode,
        IsActive = supplier.IsActive,
        CreatedAtUtc = supplier.CreatedAtUtc,
        UpdatedAtUtc = supplier.UpdatedAtUtc
    };
}
