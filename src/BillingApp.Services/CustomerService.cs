using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _repository;

    public CustomerService(ICustomerRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResultDto<CustomerDto>> GetPagedAsync(ListQuery query)
    {
        var (search, page, pageSize, isActive) = query.Normalize();
        var (items, totalCount) = await _repository.GetPagedAsync(search, page, pageSize, isActive);

        return new PagedResultDto<CustomerDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ServiceResult<CustomerDto>> GetByIdAsync(int id)
    {
        var customer = await _repository.GetByIdAsync(id);
        return customer is null
            ? ServiceResult<CustomerDto>.NotFound($"Customer {id} was not found.")
            : ServiceResult<CustomerDto>.Ok(MapToDto(customer));
    }

    public async Task<ServiceResult<CustomerDto>> CreateAsync(CreateCustomerDto request)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<CustomerDto>.BadRequest("Customer name is required.");
        }

        var (isValid, normalizedGstin, normalizedStateCode, error) =
            GstinValidator.Validate(request.Gstin, request.StateCode);
        if (!isValid)
        {
            return ServiceResult<CustomerDto>.BadRequest(error!);
        }

        var now = DateTime.UtcNow;
        var customer = new Customer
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

        await _repository.AddAsync(customer);
        return ServiceResult<CustomerDto>.Created(MapToDto(customer));
    }

    public async Task<ServiceResult<CustomerDto>> UpdateAsync(int id, UpdateCustomerDto request)
    {
        var customer = await _repository.GetByIdForUpdateAsync(id);
        if (customer is null)
        {
            return ServiceResult<CustomerDto>.NotFound($"Customer {id} was not found.");
        }

        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<CustomerDto>.BadRequest("Customer name is required.");
        }

        var (isValid, normalizedGstin, normalizedStateCode, error) =
            GstinValidator.Validate(request.Gstin, request.StateCode);
        if (!isValid)
        {
            return ServiceResult<CustomerDto>.BadRequest(error!);
        }

        customer.Name = name;
        customer.Phone = TrimOrNull(request.Phone);
        customer.Email = TrimOrNull(request.Email);
        customer.Address = TrimOrNull(request.Address);
        customer.Gstin = normalizedGstin;
        customer.StateCode = normalizedStateCode;
        customer.UpdatedAtUtc = DateTime.UtcNow;

        await _repository.UpdateAsync(customer);
        return ServiceResult<CustomerDto>.Ok(MapToDto(customer));
    }

    public Task<ServiceResult<CustomerDto>> ActivateAsync(int id) => SetActiveAsync(id, true);

    public Task<ServiceResult<CustomerDto>> DeactivateAsync(int id) => SetActiveAsync(id, false);

    private async Task<ServiceResult<CustomerDto>> SetActiveAsync(int id, bool isActive)
    {
        var customer = await _repository.GetByIdForUpdateAsync(id);
        if (customer is null)
        {
            return ServiceResult<CustomerDto>.NotFound($"Customer {id} was not found.");
        }

        customer.IsActive = isActive;
        customer.UpdatedAtUtc = DateTime.UtcNow;
        await _repository.UpdateAsync(customer);
        return ServiceResult<CustomerDto>.Ok(MapToDto(customer));
    }

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CustomerDto MapToDto(Customer customer) => new()
    {
        Id = customer.Id,
        Name = customer.Name,
        Phone = customer.Phone,
        Email = customer.Email,
        Address = customer.Address,
        Gstin = customer.Gstin,
        StateCode = customer.StateCode,
        IsActive = customer.IsActive,
        CreatedAtUtc = customer.CreatedAtUtc,
        UpdatedAtUtc = customer.UpdatedAtUtc
    };
}
