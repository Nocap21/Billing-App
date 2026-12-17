using System.ComponentModel.DataAnnotations;

namespace BillingApp.Core.DTOs.Masters;

public class CustomerDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? Gstin { get; set; }
    public string StateCode { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public class CreateCustomerDto
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? Phone { get; set; }

    [EmailAddress]
    [MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    [MaxLength(15)]
    public string? Gstin { get; set; }

    [Required]
    [RegularExpression(@"^\d{2}$", ErrorMessage = "StateCode must be exactly 2 digits.")]
    public string StateCode { get; set; } = string.Empty;
}

public class UpdateCustomerDto
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string? Phone { get; set; }

    [EmailAddress]
    [MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    [MaxLength(15)]
    public string? Gstin { get; set; }

    [Required]
    [RegularExpression(@"^\d{2}$", ErrorMessage = "StateCode must be exactly 2 digits.")]
    public string StateCode { get; set; } = string.Empty;
}
