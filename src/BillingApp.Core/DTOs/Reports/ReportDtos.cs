using BillingApp.Core.Common;

namespace BillingApp.Core.DTOs.Reports;

public class SalesReportQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? CustomerId { get; set; }
    public int Page { get; set; } = ListQuery.DefaultPage;
    public int PageSize { get; set; } = ListQuery.DefaultPageSize;
}

public class StockReportQuery
{
    public int? CategoryId { get; set; }
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
    public int Page { get; set; } = ListQuery.DefaultPage;
    public int PageSize { get; set; } = ListQuery.DefaultPageSize;
}

public class LowStockReportQuery
{
    public int Page { get; set; } = ListQuery.DefaultPage;
    public int PageSize { get; set; } = ListQuery.DefaultPageSize;
}

public class OutstandingReportQuery
{
    public int? CustomerId { get; set; }
    public DateOnly? InvoiceDateUpTo { get; set; }
    public int Page { get; set; } = ListQuery.DefaultPage;
    public int PageSize { get; set; } = ListQuery.DefaultPageSize;
}

public class ReconciliationReportQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class SalesReportDto
{
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public SalesSummaryDto Summary { get; set; } = new();
    public IReadOnlyList<DailySalesPointDto> DailyTotals { get; set; } = [];
    public PagedResultDto<SalesReportRowDto> Invoices { get; set; } = new();
}

public class SalesSummaryDto
{
    public int InvoiceCount { get; set; }
    public decimal SubTotal { get; set; }
    public decimal CgstTotal { get; set; }
    public decimal SgstTotal { get; set; }
    public decimal IgstTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public int CancelledInvoiceCount { get; set; }
    public decimal CancelledGrandTotal { get; set; }
}

public class DailySalesPointDto
{
    public DateOnly Date { get; set; }
    public decimal GrandTotal { get; set; }
}

public class SalesReportRowDto
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal CgstTotal { get; set; }
    public decimal SgstTotal { get; set; }
    public decimal IgstTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
}

public class StockReportDto
{
    public long TotalUnits { get; set; }
    public decimal TotalStockValue { get; set; }
    public PagedResultDto<StockReportRowDto> Items { get; set; } = new();
}

public class StockReportRowDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal StockValue { get; set; }
    public bool IsActive { get; set; }
}

public class LowStockReportRowDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
    public int ReorderLevel { get; set; }
    public int Shortfall { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal EstimatedRestockCost { get; set; }
}

public class OutstandingReportDto
{
    public DateOnly InvoiceDateUpTo { get; set; }
    public decimal TotalDue { get; set; }
    public IReadOnlyList<CustomerOutstandingSubtotalDto> CustomerSubtotals { get; set; } = [];
    public PagedResultDto<OutstandingInvoiceRowDto> Invoices { get; set; } = new();
}

public class CustomerOutstandingSubtotalDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int InvoiceCount { get; set; }
    public decimal TotalDue { get; set; }
}

public class OutstandingInvoiceRowDto
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal AmountDue { get; set; }
    public int AgeDays { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
}

public class ReconciliationReportDto
{
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public int FinalizedInvoiceCount { get; set; }
    public decimal FinalizedGrandTotal { get; set; }
    public decimal PaymentsReceivedTotal { get; set; }
    public decimal PaymentsReversedTotal { get; set; }
    public decimal NetPaymentsTotal { get; set; }
    public decimal OutstandingNowOnInvoicesUpToRangeEnd { get; set; }
    public bool PaymentCheckPassed { get; set; }
    public IReadOnlyList<InvoicePaymentMismatchDto> PaymentMismatches { get; set; } = [];
    public bool StockCheckPassed { get; set; }
    public IReadOnlyList<ItemStockMismatchDto> StockMismatches { get; set; } = [];
}

public class InvoicePaymentMismatchDto
{
    public int InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal RecordedPaidAmount { get; set; }
    public decimal SumOfReceivedPayments { get; set; }
    public decimal Difference { get; set; }
}

public class ItemStockMismatchDto
{
    public int ItemId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
    public int LatestLedgerBalanceAfter { get; set; }
}

public class DashboardDto
{
    public decimal TodaySalesTotal { get; set; }
    public int TodayInvoiceCount { get; set; }
    public decimal ThisMonthSalesTotal { get; set; }
    public decimal TotalOutstanding { get; set; }
    public int LowStockCount { get; set; }
    public IReadOnlyList<DailySalesPointDto> Last30DaysSales { get; set; } = [];
    public IReadOnlyList<TopSellingItemDto> TopItemsThisMonth { get; set; } = [];
}

public class TopSellingItemDto
{
    public int ItemId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}
