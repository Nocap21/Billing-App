using System.ComponentModel.DataAnnotations;

namespace BillingApp.Core.DTOs.Invoices;

public class PaymentDto
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
    public string? ReferenceNumber { get; set; }
    public DateTime PaymentDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? ReversedAtUtc { get; set; }
    public string? ReverseReason { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string RowVersion { get; set; } = string.Empty;
}

public class CreatePaymentDto
{
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Amount { get; set; }

    [Required]
    public string Method { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceNumber { get; set; }

    public DateTime PaymentDate { get; set; }

    [Required]
    public string InvoiceRowVersion { get; set; } = string.Empty;
}

public class ReversePaymentDto
{
    [Required]
    public string RowVersion { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}
