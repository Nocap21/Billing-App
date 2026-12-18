namespace BillingApp.Core.Entities;

public class DocumentCounter
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string FinancialYear { get; set; } = string.Empty;
    public int LastNumber { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
