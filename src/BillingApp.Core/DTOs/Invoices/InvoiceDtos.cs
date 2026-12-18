using System.ComponentModel.DataAnnotations;
using BillingApp.Core.Common;

namespace BillingApp.Core.DTOs.Invoices;

public class InvoiceListQuery
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public string? PaymentStatus { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = ListQuery.DefaultPage;
    public int PageSize { get; set; } = ListQuery.DefaultPageSize;

    public (string? Search, string? Status, string? PaymentStatus, DateTime? FromDate, DateTime? ToDate, int Page, int PageSize) Normalize()
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
        var normalizedStatus = string.IsNullOrWhiteSpace(Status) ? null : Status.Trim();
        var normalizedPaymentStatus = string.IsNullOrWhiteSpace(PaymentStatus) ? null : PaymentStatus.Trim();
        var normalizedPage = Page < 1 ? ListQuery.DefaultPage : Page;
        var normalizedPageSize = PageSize < 1
            ? ListQuery.DefaultPageSize
            : Math.Min(PageSize, ListQuery.MaxPageSize);

        return (normalizedSearch, normalizedStatus, normalizedPaymentStatus, FromDate, ToDate, normalizedPage, normalizedPageSize);
    }
}

public class InvoiceListItemDto
{
    public int Id { get; set; }
    public string? InvoiceNumber { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public string PlaceOfSupplyStateCode { get; set; } = string.Empty;
    public bool IsInterState { get; set; }
    public string Status { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal CgstTotal { get; set; }
    public decimal SgstTotal { get; set; }
    public decimal IgstTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public string RowVersion { get; set; } = string.Empty;
}

public class InvoiceDto : InvoiceListItemDto
{
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime? FinalizedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public IReadOnlyList<InvoiceItemDto> Items { get; set; } = [];
}

public class InvoiceItemDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string? HsnCode { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal LineSubTotal { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Igst { get; set; }
    public decimal LineTotal { get; set; }
}

public class SaveInvoiceItemDto
{
    [Range(1, int.MaxValue)]
    public int ItemId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(typeof(decimal), "0", "9999999999999999.99")]
    public decimal? UnitPrice { get; set; }
}

public class CreateInvoiceDto
{
    [Range(1, int.MaxValue)]
    public int CustomerId { get; set; }

    public DateTime InvoiceDate { get; set; }

    [Required]
    [MaxLength(100)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [Required]
    public List<SaveInvoiceItemDto> Items { get; set; } = [];
}

public class UpdateInvoiceDto
{
    [Range(1, int.MaxValue)]
    public int CustomerId { get; set; }

    public DateTime InvoiceDate { get; set; }

    [MaxLength(1000)]
    public string? Notes { get; set; }

    [Required]
    public string RowVersion { get; set; } = string.Empty;

    [Required]
    public List<SaveInvoiceItemDto> Items { get; set; } = [];
}

public class CancelInvoiceDto
{
    [Required]
    public string RowVersion { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}
