using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Exports;
using BillingApp.Core.DTOs.Reports;

namespace BillingApp.Core.Interfaces;

public interface IReportExportService
{
    Task<ServiceResult<ExportFileResult>> ExportSalesReportAsync(SalesReportQuery query);
    Task<ServiceResult<ExportFileResult>> ExportStockReportAsync(StockReportQuery query);
    Task<ServiceResult<ExportFileResult>> ExportOutstandingReportAsync(OutstandingReportQuery query);
    Task<ServiceResult<ExportFileResult>> ExportLowStockReportAsync(LowStockReportQuery query);
}
