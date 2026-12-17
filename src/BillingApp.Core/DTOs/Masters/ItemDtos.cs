using System.ComponentModel.DataAnnotations;

namespace BillingApp.Core.DTOs.Masters;

public class ItemDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? HsnCode { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int TaxRateId { get; set; }
    public string TaxRateName { get; set; } = string.Empty;
    public decimal TaxRatePercent { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public int ReorderLevel { get; set; }
    public int CurrentStock { get; set; }
    public bool IsActive { get; set; }
    public string RowVersion { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public class CreateItemDto
{
    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? HsnCode { get; set; }

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [Range(1, int.MaxValue)]
    public int TaxRateId { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal PurchasePrice { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal SalePrice { get; set; }

    [Range(0, int.MaxValue)]
    public int ReorderLevel { get; set; }
}

public class UpdateItemDto
{
    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? HsnCode { get; set; }

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [Range(1, int.MaxValue)]
    public int TaxRateId { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal PurchasePrice { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal SalePrice { get; set; }

    [Range(0, int.MaxValue)]
    public int ReorderLevel { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;
}

public class RowVersionRequestDto
{
    [Required]
    public string RowVersion { get; set; } = string.Empty;
}
