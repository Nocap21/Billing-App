namespace BillingApp.Core.Entities;

public class BusinessProfile
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Gstin { get; set; }
    public string StateCode { get; set; } = string.Empty;
    public string? Address { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
