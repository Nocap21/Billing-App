using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class ItemService : IItemService
{
    private readonly IItemRepository _itemRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ITaxRateRepository _taxRateRepository;

    public ItemService(
        IItemRepository itemRepository,
        ICategoryRepository categoryRepository,
        ITaxRateRepository taxRateRepository)
    {
        _itemRepository = itemRepository;
        _categoryRepository = categoryRepository;
        _taxRateRepository = taxRateRepository;
    }

    public async Task<PagedResultDto<ItemDto>> GetPagedAsync(ListQuery query)
    {
        var (search, page, pageSize, isActive) = query.Normalize();
        var (items, totalCount) = await _itemRepository.GetPagedAsync(search, page, pageSize, isActive);

        return new PagedResultDto<ItemDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ServiceResult<ItemDto>> GetByIdAsync(int id)
    {
        var item = await _itemRepository.GetByIdAsync(id);
        return item is null
            ? ServiceResult<ItemDto>.NotFound($"Item {id} was not found.")
            : ServiceResult<ItemDto>.Ok(MapToDto(item));
    }

    public async Task<ServiceResult<ItemDto>> CreateAsync(CreateItemDto request)
    {
        var code = request.Code.Trim();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<ItemDto>.BadRequest("Code and Name are required.");
        }

        if (request.PurchasePrice < 0m || request.SalePrice < 0m || request.ReorderLevel < 0)
        {
            return ServiceResult<ItemDto>.BadRequest("Prices and ReorderLevel must be zero or greater.");
        }

        if (await _itemRepository.ExistsByCodeAsync(code))
        {
            return ServiceResult<ItemDto>.Conflict($"Item code '{code}' already exists.");
        }

        var refError = await ValidateActiveReferencesAsync(request.CategoryId, request.TaxRateId);
        if (refError is not null)
        {
            return ServiceResult<ItemDto>.BadRequest(refError);
        }

        var now = DateTime.UtcNow;
        var item = new Item
        {
            Code = code,
            Name = name,
            HsnCode = string.IsNullOrWhiteSpace(request.HsnCode) ? null : request.HsnCode.Trim(),
            CategoryId = request.CategoryId,
            TaxRateId = request.TaxRateId,
            PurchasePrice = decimal.Round(request.PurchasePrice, 2, MidpointRounding.AwayFromZero),
            SalePrice = decimal.Round(request.SalePrice, 2, MidpointRounding.AwayFromZero),
            ReorderLevel = request.ReorderLevel,
            CurrentStock = 0,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        try
        {
            await _itemRepository.AddAsync(item);
            var created = await _itemRepository.GetByIdAsync(item.Id);
            return ServiceResult<ItemDto>.Created(MapToDto(created ?? item));
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<ItemDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<ItemDto>> UpdateAsync(int id, UpdateItemDto request)
    {
        if (!TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return ServiceResult<ItemDto>.BadRequest("A valid RowVersion is required.");
        }

        var item = await _itemRepository.GetByIdForUpdateAsync(id);
        if (item is null)
        {
            return ServiceResult<ItemDto>.NotFound($"Item {id} was not found.");
        }

        var code = request.Code.Trim();
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<ItemDto>.BadRequest("Code and Name are required.");
        }

        if (request.PurchasePrice < 0m || request.SalePrice < 0m || request.ReorderLevel < 0)
        {
            return ServiceResult<ItemDto>.BadRequest("Prices and ReorderLevel must be zero or greater.");
        }

        if (await _itemRepository.ExistsByCodeAsync(code, id))
        {
            return ServiceResult<ItemDto>.Conflict($"Item code '{code}' already exists.");
        }

        var refError = await ValidateActiveReferencesAsync(request.CategoryId, request.TaxRateId);
        if (refError is not null)
        {
            return ServiceResult<ItemDto>.BadRequest(refError);
        }

        item.Code = code;
        item.Name = name;
        item.HsnCode = string.IsNullOrWhiteSpace(request.HsnCode) ? null : request.HsnCode.Trim();
        item.CategoryId = request.CategoryId;
        item.TaxRateId = request.TaxRateId;
        item.PurchasePrice = decimal.Round(request.PurchasePrice, 2, MidpointRounding.AwayFromZero);
        item.SalePrice = decimal.Round(request.SalePrice, 2, MidpointRounding.AwayFromZero);
        item.ReorderLevel = request.ReorderLevel;
        item.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _itemRepository.UpdateAsync(item, expectedRowVersion);
            var updated = await _itemRepository.GetByIdAsync(item.Id);
            return ServiceResult<ItemDto>.Ok(MapToDto(updated ?? item));
        }
        catch (ConcurrencyConflictException ex)
        {
            return ServiceResult<ItemDto>.Conflict(ex.Message);
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<ItemDto>.Conflict(ex.Message);
        }
    }

    public Task<ServiceResult<ItemDto>> ActivateAsync(int id, RowVersionRequestDto request)
        => SetActiveAsync(id, true, request.RowVersion);

    public Task<ServiceResult<ItemDto>> DeactivateAsync(int id, RowVersionRequestDto request)
        => SetActiveAsync(id, false, request.RowVersion);

    private async Task<ServiceResult<ItemDto>> SetActiveAsync(int id, bool isActive, string rowVersion)
    {
        if (!TryDecodeRowVersion(rowVersion, out var expectedRowVersion))
        {
            return ServiceResult<ItemDto>.BadRequest("A valid RowVersion is required.");
        }

        var item = await _itemRepository.GetByIdForUpdateAsync(id);
        if (item is null)
        {
            return ServiceResult<ItemDto>.NotFound($"Item {id} was not found.");
        }

        if (isActive)
        {
            var refError = await ValidateActiveReferencesAsync(item.CategoryId, item.TaxRateId);
            if (refError is not null)
            {
                return ServiceResult<ItemDto>.BadRequest(refError);
            }
        }

        item.IsActive = isActive;
        item.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _itemRepository.UpdateAsync(item, expectedRowVersion);
            var updated = await _itemRepository.GetByIdAsync(item.Id);
            return ServiceResult<ItemDto>.Ok(MapToDto(updated ?? item));
        }
        catch (ConcurrencyConflictException ex)
        {
            return ServiceResult<ItemDto>.Conflict(ex.Message);
        }
    }

    private async Task<string?> ValidateActiveReferencesAsync(int categoryId, int taxRateId)
    {
        var category = await _categoryRepository.GetByIdAsync(categoryId);
        if (category is null || !category.IsActive)
        {
            return "Selected category does not exist or is inactive.";
        }

        var taxRate = await _taxRateRepository.GetByIdAsync(taxRateId);
        if (taxRate is null || !taxRate.IsActive)
        {
            return "Selected tax rate does not exist or is inactive.";
        }

        return null;
    }

    private static bool TryDecodeRowVersion(string? rowVersion, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrWhiteSpace(rowVersion))
        {
            return false;
        }

        try
        {
            bytes = Convert.FromBase64String(rowVersion.Trim());
            return bytes.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static ItemDto MapToDto(Item item) => new()
    {
        Id = item.Id,
        Code = item.Code,
        Name = item.Name,
        HsnCode = item.HsnCode,
        CategoryId = item.CategoryId,
        CategoryName = item.Category?.Name ?? string.Empty,
        TaxRateId = item.TaxRateId,
        TaxRateName = item.TaxRate?.Name ?? string.Empty,
        TaxRatePercent = item.TaxRate?.RatePercent ?? 0m,
        PurchasePrice = item.PurchasePrice,
        SalePrice = item.SalePrice,
        ReorderLevel = item.ReorderLevel,
        CurrentStock = item.CurrentStock,
        IsActive = item.IsActive,
        RowVersion = item.RowVersion.Length > 0 ? Convert.ToBase64String(item.RowVersion) : string.Empty,
        CreatedAtUtc = item.CreatedAtUtc,
        UpdatedAtUtc = item.UpdatedAtUtc
    };
}
