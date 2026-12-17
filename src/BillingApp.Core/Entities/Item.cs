namespace BillingApp.Core.Entities;

public class Item
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? HsnCode { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public int TaxRateId { get; set; }
    public TaxRate? TaxRate { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal SalePrice { get; set; }
    public int ReorderLevel { get; set; }
    public int CurrentStock { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
