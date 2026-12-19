namespace BillingApp.Core.DTOs.Reports;

public class SalesReportExportData
{
    public SalesSummaryDto Summary { get; init; } = new();
    public IReadOnlyList<SalesReportRowDto> Rows { get; init; } = [];
}

public class StockReportExportData
{
    public long TotalUnits { get; init; }
    public decimal TotalStockValue { get; init; }
    public IReadOnlyList<StockReportRowDto> Rows { get; init; } = [];
}

public class OutstandingReportExportData
{
    public decimal TotalDue { get; init; }
    public IReadOnlyList<OutstandingInvoiceRowDto> Rows { get; init; } = [];
}
