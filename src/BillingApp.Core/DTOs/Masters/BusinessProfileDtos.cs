using System.ComponentModel.DataAnnotations;

namespace BillingApp.Core.DTOs.Masters;

public class BusinessProfileDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Gstin { get; set; }
    public string StateCode { get; set; } = string.Empty;
    public string? Address { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public class UpdateBusinessProfileDto
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(15)]
    public string? Gstin { get; set; }

    [Required]
    [RegularExpression(@"^\d{2}$", ErrorMessage = "StateCode must be exactly 2 digits.")]
    public string StateCode { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Address { get; set; }
}
