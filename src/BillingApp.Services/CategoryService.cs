using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _repository;

    public CategoryService(ICategoryRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResultDto<CategoryDto>> GetPagedAsync(ListQuery query)
    {
        var (search, page, pageSize, isActive) = query.Normalize();
        var (items, totalCount) = await _repository.GetPagedAsync(search, page, pageSize, isActive);

        return new PagedResultDto<CategoryDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ServiceResult<CategoryDto>> GetByIdAsync(int id)
    {
        var category = await _repository.GetByIdAsync(id);
        return category is null
            ? ServiceResult<CategoryDto>.NotFound($"Category {id} was not found.")
            : ServiceResult<CategoryDto>.Ok(MapToDto(category));
    }

    public async Task<ServiceResult<CategoryDto>> CreateAsync(CreateCategoryDto request)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<CategoryDto>.BadRequest("Category name is required.");
        }

        if (await _repository.ExistsByNameAsync(name))
        {
            return ServiceResult<CategoryDto>.Conflict($"Category '{name}' already exists.");
        }

        var now = DateTime.UtcNow;
        var category = new Category
        {
            Name = name,
            Description = DocumentHelpers.TrimOrNull(request.Description),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        try
        {
            await _repository.AddAsync(category);
            return ServiceResult<CategoryDto>.Created(MapToDto(category));
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<CategoryDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<CategoryDto>> UpdateAsync(int id, UpdateCategoryDto request)
    {
        var category = await _repository.GetByIdForUpdateAsync(id);
        if (category is null)
        {
            return ServiceResult<CategoryDto>.NotFound($"Category {id} was not found.");
        }

        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<CategoryDto>.BadRequest("Category name is required.");
        }

        if (await _repository.ExistsByNameAsync(name, id))
        {
            return ServiceResult<CategoryDto>.Conflict($"Category '{name}' already exists.");
        }

        category.Name = name;
        category.Description = DocumentHelpers.TrimOrNull(request.Description);
        category.UpdatedAtUtc = DateTime.UtcNow;

        try
        {
            await _repository.UpdateAsync(category);
            return ServiceResult<CategoryDto>.Ok(MapToDto(category));
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<CategoryDto>.Conflict(ex.Message);
        }
    }

    public Task<ServiceResult<CategoryDto>> ActivateAsync(int id) => SetActiveAsync(id, true);

    public Task<ServiceResult<CategoryDto>> DeactivateAsync(int id) => SetActiveAsync(id, false);

    private async Task<ServiceResult<CategoryDto>> SetActiveAsync(int id, bool isActive)
    {
        var category = await _repository.GetByIdForUpdateAsync(id);
        if (category is null)
        {
            return ServiceResult<CategoryDto>.NotFound($"Category {id} was not found.");
        }

        category.IsActive = isActive;
        category.UpdatedAtUtc = DateTime.UtcNow;
        await _repository.UpdateAsync(category);
        return ServiceResult<CategoryDto>.Ok(MapToDto(category));
    }

    private static CategoryDto MapToDto(Category category) => new()
    {
        Id = category.Id,
        Name = category.Name,
        Description = category.Description,
        IsActive = category.IsActive,
        CreatedAtUtc = category.CreatedAtUtc,
        UpdatedAtUtc = category.UpdatedAtUtc
    };
}
