namespace BillingApp.Core.Entities;

public class StockLedger
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public Item? Item { get; set; }
    public StockMovementType MovementType { get; set; }
    public int QuantityChange { get; set; }
    public int BalanceAfter { get; set; }
    public string ReferenceType { get; set; } = string.Empty;
    public int ReferenceId { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
