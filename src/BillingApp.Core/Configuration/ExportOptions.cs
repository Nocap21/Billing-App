namespace BillingApp.Core.Configuration;

public class ExportOptions
{
    public const string SectionName = "Exports";

    public int MaxRows { get; set; } = 50_000;
}
