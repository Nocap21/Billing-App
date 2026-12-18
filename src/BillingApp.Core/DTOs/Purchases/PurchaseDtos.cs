using System.ComponentModel.DataAnnotations;
using BillingApp.Core.Common;

namespace BillingApp.Core.DTOs.Purchases;

public class PurchaseListQuery
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = ListQuery.DefaultPage;
    public int PageSize { get; set; } = ListQuery.DefaultPageSize;

    public (string? Search, string? Status, DateTime? FromDate, DateTime? ToDate, int Page, int PageSize) Normalize()
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
        var normalizedStatus = string.IsNullOrWhiteSpace(Status) ? null : Status.Trim();
        var normalizedPage = Page < 1 ? ListQuery.DefaultPage : Page;
        var normalizedPageSize = PageSize < 1
            ? ListQuery.DefaultPageSize
            : Math.Min(PageSize, ListQuery.MaxPageSize);

        return (normalizedSearch, normalizedStatus, FromDate, ToDate, normalizedPage, normalizedPageSize);
    }
}

public class PurchaseDto
{
    public int Id { get; set; }
    public string? PurchaseNumber { get; set; }
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public DateTime PurchaseDate { get; set; }
    public string? SupplierInvoiceNumber { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public string? Notes { get; set; }
    public DateTime? PostedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public string RowVersion { get; set; } = string.Empty;
    public IReadOnlyList<PurchaseItemDto> Items { get; set; } = [];
}

public class PurchaseItemDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal LineSubTotal { get; set; }
    public decimal LineTax { get; set; }
    public decimal LineTotal { get; set; }
}

public class SavePurchaseItemDto
{
    [Range(1, int.MaxValue)]
    public int ItemId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal UnitPrice { get; set; }
}

public class CreatePurchaseDto
{
    [Range(1, int.MaxValue)]
    public int SupplierId { get; set; }

    public DateTime PurchaseDate { get; set; }

    [MaxLength(100)]
    public string? SupplierInvoiceNumber { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [Required]
    public List<SavePurchaseItemDto> Items { get; set; } = [];
}

public class UpdatePurchaseDto
{
    [Range(1, int.MaxValue)]
    public int SupplierId { get; set; }

    public DateTime PurchaseDate { get; set; }

    [MaxLength(100)]
    public string? SupplierInvoiceNumber { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;

    [Required]
    public List<SavePurchaseItemDto> Items { get; set; } = [];
}

public class CancelPurchaseDto
{
    [Required]
    public string RowVersion { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}
