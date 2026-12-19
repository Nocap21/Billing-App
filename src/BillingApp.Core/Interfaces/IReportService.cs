using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Reports;

namespace BillingApp.Core.Interfaces;

public interface IReportService
{
    Task<ServiceResult<SalesReportDto>> GetSalesReportAsync(SalesReportQuery query);
    Task<StockReportDto> GetStockReportAsync(StockReportQuery query);
    Task<PagedResultDto<LowStockReportRowDto>> GetLowStockReportAsync(LowStockReportQuery query);
    Task<ServiceResult<OutstandingReportDto>> GetOutstandingReportAsync(OutstandingReportQuery query);
    Task<ServiceResult<ReconciliationReportDto>> GetReconciliationReportAsync(ReconciliationReportQuery query);
    Task<DashboardDto> GetDashboardAsync();
}
