using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Reports;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class ReportService : IReportService
{
    private const int MaxDateRangeDays = 366;
    private readonly IReportRepository _reportRepository;

    public ReportService(IReportRepository reportRepository)
    {
        _reportRepository = reportRepository;
    }

    public async Task<ServiceResult<SalesReportDto>> GetSalesReportAsync(SalesReportQuery query)
    {
        var (fromDate, toDate, error) = ResolveAndValidateDateRange(query.From, query.To);
        if (error is not null)
        {
            return ServiceResult<SalesReportDto>.BadRequest(error);
        }

        var (page, pageSize) = NormalizePaging(query.Page, query.PageSize);
        var (utcStart, utcEndExclusive) = ConvertIstDateRangeToUtc(fromDate, toDate);

        var report = await _reportRepository.GetSalesReportAsync(
            fromDate,
            toDate,
            utcStart,
            utcEndExclusive,
            query.CustomerId,
            page,
            pageSize);

        return ServiceResult<SalesReportDto>.Ok(report);
    }

    public Task<StockReportDto> GetStockReportAsync(StockReportQuery query)
    {
        var (page, pageSize) = NormalizePaging(query.Page, query.PageSize);
        var search = DocumentHelpers.TrimOrNull(query.Search);
        return _reportRepository.GetStockReportAsync(query.CategoryId, search, query.IsActive, page, pageSize);
    }

    public Task<PagedResultDto<LowStockReportRowDto>> GetLowStockReportAsync(LowStockReportQuery query)
    {
        var (page, pageSize) = NormalizePaging(query.Page, query.PageSize);
        return _reportRepository.GetLowStockReportAsync(page, pageSize);
    }

    public async Task<ServiceResult<OutstandingReportDto>> GetOutstandingReportAsync(OutstandingReportQuery query)
    {
        var todayIst = GetTodayIstDateOnly();
        var invoiceDateUpTo = query.InvoiceDateUpTo ?? todayIst;
        var (page, pageSize) = NormalizePaging(query.Page, query.PageSize);
        var (_, utcEndExclusive) = ConvertIstDateRangeToUtc(invoiceDateUpTo, invoiceDateUpTo);

        var report = await _reportRepository.GetOutstandingReportAsync(
            invoiceDateUpTo,
            utcEndExclusive,
            query.CustomerId,
            page,
            pageSize);

        return ServiceResult<OutstandingReportDto>.Ok(report);
    }

    public async Task<ServiceResult<ReconciliationReportDto>> GetReconciliationReportAsync(ReconciliationReportQuery query)
    {
        var (fromDate, toDate, error) = ResolveAndValidateDateRange(query.From, query.To);
        if (error is not null)
        {
            return ServiceResult<ReconciliationReportDto>.BadRequest(error);
        }

        var (utcStart, utcEndExclusive) = ConvertIstDateRangeToUtc(fromDate, toDate);
        var report = await _reportRepository.GetReconciliationReportAsync(
            fromDate,
            toDate,
            utcStart,
            utcEndExclusive);

        return ServiceResult<ReconciliationReportDto>.Ok(report);
    }

    public Task<DashboardDto> GetDashboardAsync()
    {
        var todayIst = GetTodayIstDateOnly();
        var monthStartIst = new DateOnly(todayIst.Year, todayIst.Month, 1);
        var last30DaysStartIst = todayIst.AddDays(-29);

        var (utcTodayStart, utcTomorrowStart) = ConvertIstDateRangeToUtc(todayIst, todayIst);
        var (utcMonthStart, _) = ConvertIstDateRangeToUtc(monthStartIst, monthStartIst);
        var (utcLast30DaysStart, _) = ConvertIstDateRangeToUtc(last30DaysStartIst, last30DaysStartIst);

        return _reportRepository.GetDashboardAsync(
            todayIst,
            utcTodayStart,
            utcTomorrowStart,
            utcMonthStart,
            utcLast30DaysStart);
    }

    internal static DateOnly GetTodayIstDateOnly()
        => DateOnly.FromDateTime(DocumentHelpers.GetTodayIstDate());

    internal static (DateOnly FromDate, DateOnly ToDate, string? Error) ResolveAndValidateDateRange(
        DateOnly? from,
        DateOnly? to)
    {
        var todayIst = GetTodayIstDateOnly();
        var fromDate = from ?? new DateOnly(todayIst.Year, todayIst.Month, 1);
        var toDate = to ?? todayIst;

        if (fromDate > toDate)
        {
            return (fromDate, toDate, "From date cannot be later than To date.");
        }

        var totalDays = toDate.DayNumber - fromDate.DayNumber + 1;
        if (totalDays > MaxDateRangeDays)
        {
            return (fromDate, toDate, $"Date range cannot exceed {MaxDateRangeDays} days.");
        }

        return (fromDate, toDate, null);
    }

    internal static (DateTime UtcStart, DateTime UtcEndExclusive) ConvertIstDateRangeToUtc(
        DateOnly fromDate,
        DateOnly toDate)
    {
        var istZone = DocumentHelpers.GetIndiaTimeZone();
        var istStart = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var istEndExclusive = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        var utcStart = TimeZoneInfo.ConvertTimeToUtc(istStart, istZone);
        var utcEndExclusive = TimeZoneInfo.ConvertTimeToUtc(istEndExclusive, istZone);
        return (utcStart, utcEndExclusive);
    }

    private static (int Page, int PageSize) NormalizePaging(int page, int pageSize)
    {
        var normalizedPage = page < 1 ? ListQuery.DefaultPage : page;
        var normalizedPageSize = pageSize < 1
            ? ListQuery.DefaultPageSize
            : Math.Min(pageSize, ListQuery.MaxPageSize);

        return (normalizedPage, normalizedPageSize);
    }
}
