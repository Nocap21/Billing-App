using System.Globalization;
using BillingApp.Core.Common;
using BillingApp.Core.Configuration;
using BillingApp.Core.DTOs.Exports;
using BillingApp.Core.DTOs.Reports;
using BillingApp.Core.Interfaces;
using ClosedXML.Excel;
using Microsoft.Extensions.Options;

namespace BillingApp.Services;

public class ReportExportService : IReportExportService
{
    private const string ExcelContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly IReportRepository _reportRepository;
    private readonly int _maxRows;

    public ReportExportService(
        IReportRepository reportRepository,
        IOptions<ExportOptions> exportOptions)
    {
        _reportRepository = reportRepository;
        _maxRows = exportOptions.Value.MaxRows > 0 ? exportOptions.Value.MaxRows : 50_000;
    }

    public async Task<ServiceResult<ExportFileResult>> ExportSalesReportAsync(SalesReportQuery query)
    {
        var (fromDate, toDate, error) = ReportService.ResolveAndValidateDateRange(query.From, query.To);
        if (error is not null)
        {
            return ServiceResult<ExportFileResult>.BadRequest(error);
        }

        var (utcStart, utcEndExclusive) = ReportService.ConvertIstDateRangeToUtc(fromDate, toDate);
        var count = await _reportRepository.CountSalesReportRowsAsync(utcStart, utcEndExclusive, query.CustomerId);
        if (count > _maxRows)
        {
            return TooManyRowsResult(count);
        }

        var data = await _reportRepository.GetSalesReportExportAsync(utcStart, utcEndExclusive, query.CustomerId);
        var filterSummary = $"From {fromDate:dd-MMM-yyyy} to {toDate:dd-MMM-yyyy}" +
            (query.CustomerId.HasValue ? $", CustomerId={query.CustomerId.Value}" : string.Empty);

        var bytes = BuildWorkbook(
            "Sales",
            "Sales Report",
            filterSummary,
            [
                "Invoice Number", "Invoice Date", "Customer",
                "Subtotal", "CGST", "SGST", "IGST", "Grand Total", "Payment Status"
            ],
            ws =>
            {
                var rowIdx = 3;
                foreach (var item in data.Rows)
                {
                    SetSafeTextCell(ws.Cell(rowIdx, 1), item.InvoiceNumber);
                    SetDateCell(ws.Cell(rowIdx, 2), DocumentHelpers.ToIndiaDate(item.InvoiceDate));
                    SetSafeTextCell(ws.Cell(rowIdx, 3), item.CustomerName);
                    SetMoneyCell(ws.Cell(rowIdx, 4), item.SubTotal);
                    SetMoneyCell(ws.Cell(rowIdx, 5), item.CgstTotal);
                    SetMoneyCell(ws.Cell(rowIdx, 6), item.SgstTotal);
                    SetMoneyCell(ws.Cell(rowIdx, 7), item.IgstTotal);
                    SetMoneyCell(ws.Cell(rowIdx, 8), item.GrandTotal);
                    SetSafeTextCell(ws.Cell(rowIdx, 9), item.PaymentStatus);
                    rowIdx++;
                }

                SetTotalsLabel(ws.Cell(rowIdx, 1), $"Total ({data.Summary.InvoiceCount})");
                SetMoneyCell(ws.Cell(rowIdx, 4), data.Summary.SubTotal);
                SetMoneyCell(ws.Cell(rowIdx, 5), data.Summary.CgstTotal);
                SetMoneyCell(ws.Cell(rowIdx, 6), data.Summary.SgstTotal);
                SetMoneyCell(ws.Cell(rowIdx, 7), data.Summary.IgstTotal);
                SetMoneyCell(ws.Cell(rowIdx, 8), data.Summary.GrandTotal);
                StyleTotalsRow(ws, rowIdx, 9);
            });

        return OkFile("sales", bytes);
    }

    public async Task<ServiceResult<ExportFileResult>> ExportStockReportAsync(StockReportQuery query)
    {
        var search = DocumentHelpers.TrimOrNull(query.Search);
        var count = await _reportRepository.CountStockReportRowsAsync(query.CategoryId, search, query.IsActive);
        if (count > _maxRows)
        {
            return TooManyRowsResult(count);
        }

        var data = await _reportRepository.GetStockReportExportAsync(query.CategoryId, search, query.IsActive);
        var filterParts = new List<string>();
        if (query.CategoryId.HasValue) filterParts.Add($"CategoryId={query.CategoryId.Value}");
        if (!string.IsNullOrWhiteSpace(search)) filterParts.Add($"Search={search}");
        if (query.IsActive.HasValue) filterParts.Add($"Active={query.IsActive.Value}");
        var filterSummary = filterParts.Count > 0 ? string.Join(", ", filterParts) : "All items";

        var bytes = BuildWorkbook(
            "Stock",
            "Stock Report",
            filterSummary,
            ["Code", "Item Name", "Category", "Current Stock", "Purchase Price", "Stock Value", "Active"],
            ws =>
            {
                var rowIdx = 3;
                foreach (var item in data.Rows)
                {
                    SetSafeTextCell(ws.Cell(rowIdx, 1), item.Code);
                    SetSafeTextCell(ws.Cell(rowIdx, 2), item.Name);
                    SetSafeTextCell(ws.Cell(rowIdx, 3), item.CategoryName);
                    SetQuantityCell(ws.Cell(rowIdx, 4), item.CurrentStock);
                    SetMoneyCell(ws.Cell(rowIdx, 5), item.PurchasePrice);
                    SetMoneyCell(ws.Cell(rowIdx, 6), item.StockValue);
                    SetSafeTextCell(ws.Cell(rowIdx, 7), item.IsActive ? "Yes" : "No");
                    rowIdx++;
                }

                SetTotalsLabel(ws.Cell(rowIdx, 1), "Total");
                SetQuantityCell(ws.Cell(rowIdx, 4), data.TotalUnits);
                SetMoneyCell(ws.Cell(rowIdx, 6), data.TotalStockValue);
                StyleTotalsRow(ws, rowIdx, 7);
            });

        return OkFile("stock", bytes);
    }

    public async Task<ServiceResult<ExportFileResult>> ExportOutstandingReportAsync(OutstandingReportQuery query)
    {
        var todayIst = ReportService.GetTodayIstDateOnly();
        var invoiceDateUpTo = query.InvoiceDateUpTo ?? todayIst;
        var (_, utcEndExclusive) = ReportService.ConvertIstDateRangeToUtc(invoiceDateUpTo, invoiceDateUpTo);

        var count = await _reportRepository.CountOutstandingReportRowsAsync(utcEndExclusive, query.CustomerId);
        if (count > _maxRows)
        {
            return TooManyRowsResult(count);
        }

        var data = await _reportRepository.GetOutstandingReportExportAsync(
            invoiceDateUpTo,
            utcEndExclusive,
            query.CustomerId);

        var filterSummary = $"Up To {invoiceDateUpTo:dd-MMM-yyyy}" +
            (query.CustomerId.HasValue ? $", CustomerId={query.CustomerId.Value}" : string.Empty);

        var bytes = BuildWorkbook(
            "Outstanding",
            "Outstanding Invoices Report",
            filterSummary,
            [
                "Invoice Number", "Invoice Date", "Customer",
                "Grand Total", "Paid Amount", "Amount Due", "Age (Days)", "Payment Status"
            ],
            ws =>
            {
                var rowIdx = 3;
                foreach (var item in data.Rows)
                {
                    SetSafeTextCell(ws.Cell(rowIdx, 1), item.InvoiceNumber);
                    SetDateCell(ws.Cell(rowIdx, 2), DocumentHelpers.ToIndiaDate(item.InvoiceDate));
                    SetSafeTextCell(ws.Cell(rowIdx, 3), item.CustomerName);
                    SetMoneyCell(ws.Cell(rowIdx, 4), item.GrandTotal);
                    SetMoneyCell(ws.Cell(rowIdx, 5), item.PaidAmount);
                    SetMoneyCell(ws.Cell(rowIdx, 6), item.AmountDue);
                    SetQuantityCell(ws.Cell(rowIdx, 7), item.AgeDays);
                    SetSafeTextCell(ws.Cell(rowIdx, 8), item.PaymentStatus);
                    rowIdx++;
                }

                SetTotalsLabel(ws.Cell(rowIdx, 1), "Total");
                SetMoneyCell(ws.Cell(rowIdx, 6), data.TotalDue);
                StyleTotalsRow(ws, rowIdx, 8);
            });

        return OkFile("outstanding", bytes);
    }

    public async Task<ServiceResult<ExportFileResult>> ExportLowStockReportAsync(LowStockReportQuery query)
    {
        var count = await _reportRepository.CountLowStockReportRowsAsync();
        if (count > _maxRows)
        {
            return TooManyRowsResult(count);
        }

        var rows = await _reportRepository.GetLowStockReportExportAsync();
        var totalCurrentStock = rows.Sum(x => (long)x.CurrentStock);
        var totalReorderLevel = rows.Sum(x => (long)x.ReorderLevel);
        var totalShortfall = rows.Sum(x => (long)x.Shortfall);
        var totalEstimatedRestockCost = rows.Sum(x => x.EstimatedRestockCost);

        var bytes = BuildWorkbook(
            "Low Stock",
            "Low Stock Report",
            "Active items at or below reorder level",
            ["Code", "Item Name", "Category", "Current Stock", "Reorder Level", "Shortfall", "Est. Restock Cost"],
            ws =>
            {
                var rowIdx = 3;
                foreach (var item in rows)
                {
                    SetSafeTextCell(ws.Cell(rowIdx, 1), item.Code);
                    SetSafeTextCell(ws.Cell(rowIdx, 2), item.Name);
                    SetSafeTextCell(ws.Cell(rowIdx, 3), item.CategoryName);
                    SetQuantityCell(ws.Cell(rowIdx, 4), item.CurrentStock);
                    SetQuantityCell(ws.Cell(rowIdx, 5), item.ReorderLevel);
                    SetQuantityCell(ws.Cell(rowIdx, 6), item.Shortfall);
                    SetMoneyCell(ws.Cell(rowIdx, 7), item.EstimatedRestockCost);
                    rowIdx++;
                }

                SetTotalsLabel(ws.Cell(rowIdx, 1), $"Total ({rows.Count})");
                SetQuantityCell(ws.Cell(rowIdx, 4), totalCurrentStock);
                SetQuantityCell(ws.Cell(rowIdx, 5), totalReorderLevel);
                SetQuantityCell(ws.Cell(rowIdx, 6), totalShortfall);
                SetMoneyCell(ws.Cell(rowIdx, 7), totalEstimatedRestockCost);
                StyleTotalsRow(ws, rowIdx, 7);
            });

        return OkFile("low-stock", bytes);
    }

    private ServiceResult<ExportFileResult> TooManyRowsResult(int count)
        => ServiceResult<ExportFileResult>.BadRequest(
            $"Export exceeds the maximum limit of {_maxRows:N0} rows ({count:N0} rows matched). Please narrow your filters and try again.");

    private static ServiceResult<ExportFileResult> OkFile(string reportSlug, byte[] content)
    {
        var todayIst = ReportService.GetTodayIstDateOnly().ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return ServiceResult<ExportFileResult>.Ok(new ExportFileResult
        {
            Content = content,
            ContentType = ExcelContentType,
            FileName = $"{reportSlug}-{todayIst}.xlsx"
        });
    }

    private static byte[] BuildWorkbook(
        string sheetName,
        string reportTitle,
        string filtersSummary,
        string[] headers,
        Action<IXLWorksheet> populateBody)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add(sheetName);

        var generatedIst = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DocumentHelpers.GetIndiaTimeZone());
        var titleText = $"{reportTitle} | Filters: {filtersSummary} | Generated: {generatedIst:dd-MMM-yyyy HH:mm} IST";

        var titleRange = worksheet.Range(1, 1, 1, headers.Length);
        titleRange.Merge();
        worksheet.Cell(1, 1).Value = titleText;
        worksheet.Cell(1, 1).Style.Font.Bold = true;
        worksheet.Cell(1, 1).Style.Font.FontSize = 11;

        for (var col = 0; col < headers.Length; col++)
        {
            var cell = worksheet.Cell(2, col + 1);
            cell.Value = headers[col];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
            cell.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        }

        worksheet.SheetView.FreezeRows(2);

        populateBody(worksheet);

        worksheet.Columns(1, headers.Length).AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void SetSafeTextCell(IXLCell cell, string? value)
    {
        var text = value ?? string.Empty;
        var trimmed = text.TrimStart();
        cell.Value = text;
        cell.Style.NumberFormat.Format = "@";
        if (trimmed.Length > 0 && (trimmed[0] == '=' || trimmed[0] == '+' || trimmed[0] == '-' || trimmed[0] == '@'))
        {
            cell.Style.IncludeQuotePrefix = true;
        }
    }

    private static void SetMoneyCell(IXLCell cell, decimal value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = "0.00";
    }

    private static void SetQuantityCell(IXLCell cell, long value)
    {
        cell.Value = value;
        cell.Style.NumberFormat.Format = "0";
    }

    private static void SetDateCell(IXLCell cell, DateTime istDate)
    {
        cell.Value = istDate;
        cell.Style.DateFormat.Format = "dd-mmm-yyyy";
    }

    private static void SetTotalsLabel(IXLCell cell, string label)
    {
        cell.Value = label;
    }

    private static void StyleTotalsRow(IXLWorksheet worksheet, int rowIdx, int columnCount)
    {
        var range = worksheet.Range(rowIdx, 1, rowIdx, columnCount);
        range.Style.Font.Bold = true;
        range.Style.Border.TopBorder = XLBorderStyleValues.Thin;
    }
}
