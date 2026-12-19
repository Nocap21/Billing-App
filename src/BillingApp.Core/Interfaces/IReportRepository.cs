using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Reports;

namespace BillingApp.Core.Interfaces;

public interface IReportRepository
{
    Task<SalesReportDto> GetSalesReportAsync(
        DateOnly fromDate,
        DateOnly toDate,
        DateTime utcStart,
        DateTime utcEndExclusive,
        int? customerId,
        int page,
        int pageSize);

    Task<StockReportDto> GetStockReportAsync(
        int? categoryId,
        string? search,
        bool? isActive,
        int page,
        int pageSize);

    Task<PagedResultDto<LowStockReportRowDto>> GetLowStockReportAsync(int page, int pageSize);

    Task<OutstandingReportDto> GetOutstandingReportAsync(
        DateOnly invoiceDateUpTo,
        DateTime utcEndExclusive,
        int? customerId,
        int page,
        int pageSize);

    Task<ReconciliationReportDto> GetReconciliationReportAsync(
        DateOnly fromDate,
        DateOnly toDate,
        DateTime utcStart,
        DateTime utcEndExclusive);

    Task<DashboardDto> GetDashboardAsync(
        DateOnly todayIst,
        DateTime utcTodayStart,
        DateTime utcTomorrowStart,
        DateTime utcMonthStart,
        DateTime utcLast30DaysStart);

    Task<int> CountSalesReportRowsAsync(DateTime utcStart, DateTime utcEndExclusive, int? customerId);
    Task<SalesReportExportData> GetSalesReportExportAsync(DateTime utcStart, DateTime utcEndExclusive, int? customerId);

    Task<int> CountStockReportRowsAsync(int? categoryId, string? search, bool? isActive);
    Task<StockReportExportData> GetStockReportExportAsync(int? categoryId, string? search, bool? isActive);

    Task<int> CountLowStockReportRowsAsync();
    Task<IReadOnlyList<LowStockReportRowDto>> GetLowStockReportExportAsync();

    Task<int> CountOutstandingReportRowsAsync(DateTime utcEndExclusive, int? customerId);
    Task<OutstandingReportExportData> GetOutstandingReportExportAsync(DateOnly invoiceDateUpTo, DateTime utcEndExclusive, int? customerId);
}
