using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Reports;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class ReportRepository : IReportRepository
{
    private const int IstOffsetMinutes = 330;
    private readonly BillingDbContext _dbContext;

    public ReportRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<SalesReportDto> GetSalesReportAsync(
        DateOnly fromDate,
        DateOnly toDate,
        DateTime utcStart,
        DateTime utcEndExclusive,
        int? customerId,
        int page,
        int pageSize)
    {
        var baseQuery = _dbContext.Invoices
            .AsNoTracking()
            .Where(x => x.InvoiceDate >= utcStart && x.InvoiceDate < utcEndExclusive);

        if (customerId.HasValue)
        {
            baseQuery = baseQuery.Where(x => x.CustomerId == customerId.Value);
        }

        var finalizedQuery = baseQuery.Where(x => x.Status == InvoiceStatus.Finalized);
        var cancelledQuery = baseQuery.Where(x => x.Status == InvoiceStatus.Cancelled);

        var finalizedSummary = await finalizedQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                SubTotal = g.Sum(x => x.SubTotal),
                CgstTotal = g.Sum(x => x.CgstTotal),
                SgstTotal = g.Sum(x => x.SgstTotal),
                IgstTotal = g.Sum(x => x.IgstTotal),
                GrandTotal = g.Sum(x => x.GrandTotal)
            })
            .FirstOrDefaultAsync();

        var cancelledSummary = await cancelledQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                GrandTotal = g.Sum(x => x.GrandTotal)
            })
            .FirstOrDefaultAsync();

        var dailyRaw = await finalizedQuery
            .GroupBy(x => new
            {
                Year = x.InvoiceDate.AddMinutes(IstOffsetMinutes).Year,
                Month = x.InvoiceDate.AddMinutes(IstOffsetMinutes).Month,
                Day = x.InvoiceDate.AddMinutes(IstOffsetMinutes).Day
            })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                g.Key.Day,
                GrandTotal = g.Sum(x => x.GrandTotal)
            })
            .ToListAsync();

        var dailyTotals = dailyRaw
            .Select(x => new DailySalesPointDto
            {
                Date = new DateOnly(x.Year, x.Month, x.Day),
                GrandTotal = RoundMoney(x.GrandTotal)
            })
            .OrderBy(x => x.Date)
            .ToList();

        var totalCount = finalizedSummary?.Count ?? 0;
        var rows = await finalizedQuery
            .OrderByDescending(x => x.InvoiceDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new SalesReportRowDto
            {
                Id = x.Id,
                InvoiceNumber = x.InvoiceNumber ?? string.Empty,
                InvoiceDate = x.InvoiceDate,
                CustomerId = x.CustomerId,
                CustomerName = x.Customer != null ? x.Customer.Name : string.Empty,
                SubTotal = x.SubTotal,
                CgstTotal = x.CgstTotal,
                SgstTotal = x.SgstTotal,
                IgstTotal = x.IgstTotal,
                GrandTotal = x.GrandTotal,
                PaymentStatus = x.PaymentStatus.ToString()
            })
            .ToListAsync();

        return new SalesReportDto
        {
            FromDate = fromDate,
            ToDate = toDate,
            Summary = new SalesSummaryDto
            {
                InvoiceCount = finalizedSummary?.Count ?? 0,
                SubTotal = RoundMoney(finalizedSummary?.SubTotal ?? 0m),
                CgstTotal = RoundMoney(finalizedSummary?.CgstTotal ?? 0m),
                SgstTotal = RoundMoney(finalizedSummary?.SgstTotal ?? 0m),
                IgstTotal = RoundMoney(finalizedSummary?.IgstTotal ?? 0m),
                GrandTotal = RoundMoney(finalizedSummary?.GrandTotal ?? 0m),
                CancelledInvoiceCount = cancelledSummary?.Count ?? 0,
                CancelledGrandTotal = RoundMoney(cancelledSummary?.GrandTotal ?? 0m)
            },
            DailyTotals = dailyTotals,
            Invoices = new PagedResultDto<SalesReportRowDto>
            {
                Items = rows,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            }
        };
    }

    public async Task<StockReportDto> GetStockReportAsync(
        int? categoryId,
        string? search,
        bool? isActive,
        int page,
        int pageSize)
    {
        var query = _dbContext.Items
            .AsNoTracking()
            .AsQueryable();

        if (categoryId.HasValue)
        {
            query = query.Where(x => x.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }

        if (isActive.HasValue)
        {
            query = query.Where(x => x.IsActive == isActive.Value);
        }

        var summary = await query
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalCount = g.Count(),
                TotalUnits = g.Sum(x => (long)x.CurrentStock),
                TotalStockValue = g.Sum(x => x.CurrentStock * x.PurchasePrice)
            })
            .FirstOrDefaultAsync();

        var totalCount = summary?.TotalCount ?? 0;
        var items = await query
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new StockReportRowDto
            {
                Id = x.Id,
                Code = x.Code,
                Name = x.Name,
                CategoryId = x.CategoryId,
                CategoryName = x.Category != null ? x.Category.Name : string.Empty,
                CurrentStock = x.CurrentStock,
                PurchasePrice = x.PurchasePrice,
                StockValue = x.CurrentStock * x.PurchasePrice,
                IsActive = x.IsActive
            })
            .ToListAsync();

        return new StockReportDto
        {
            TotalUnits = summary?.TotalUnits ?? 0L,
            TotalStockValue = RoundMoney(summary?.TotalStockValue ?? 0m),
            Items = new PagedResultDto<StockReportRowDto>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            }
        };
    }

    public async Task<PagedResultDto<LowStockReportRowDto>> GetLowStockReportAsync(int page, int pageSize)
    {
        var query = BuildLowStockQuery();

        var totalCount = await query.CountAsync();
        var items = await ProjectLowStockRows(query)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        RoundEstimatedRestockCosts(items);

        return new PagedResultDto<LowStockReportRowDto>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<OutstandingReportDto> GetOutstandingReportAsync(
        DateOnly invoiceDateUpTo,
        DateTime utcEndExclusive,
        int? customerId,
        int page,
        int pageSize)
    {
        var query = _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.InvoiceDate < utcEndExclusive &&
                x.GrandTotal > x.PaidAmount);

        if (customerId.HasValue)
        {
            query = query.Where(x => x.CustomerId == customerId.Value);
        }

        var summary = await query
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalCount = g.Count(),
                TotalDue = g.Sum(x => x.GrandTotal - x.PaidAmount)
            })
            .FirstOrDefaultAsync();

        var customerSubtotalsRaw = await query
            .GroupBy(x => new
            {
                x.CustomerId,
                CustomerName = x.Customer != null ? x.Customer.Name : string.Empty
            })
            .Select(g => new CustomerOutstandingSubtotalDto
            {
                CustomerId = g.Key.CustomerId,
                CustomerName = g.Key.CustomerName,
                InvoiceCount = g.Count(),
                TotalDue = g.Sum(x => x.GrandTotal - x.PaidAmount)
            })
            .ToListAsync();

        var customerSubtotals = customerSubtotalsRaw
            .Select(x => new CustomerOutstandingSubtotalDto
            {
                CustomerId = x.CustomerId,
                CustomerName = x.CustomerName,
                InvoiceCount = x.InvoiceCount,
                TotalDue = RoundMoney(x.TotalDue)
            })
            .OrderByDescending(x => x.TotalDue)
            .ThenBy(x => x.CustomerName)
            .ToList();

        var totalCount = summary?.TotalCount ?? 0;
        var rows = await query
            .OrderBy(x => x.InvoiceDate)
            .ThenBy(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new OutstandingInvoiceRowDto
            {
                Id = x.Id,
                InvoiceNumber = x.InvoiceNumber ?? string.Empty,
                InvoiceDate = x.InvoiceDate,
                CustomerId = x.CustomerId,
                CustomerName = x.Customer != null ? x.Customer.Name : string.Empty,
                GrandTotal = x.GrandTotal,
                PaidAmount = x.PaidAmount,
                AmountDue = x.GrandTotal - x.PaidAmount,
                PaymentStatus = x.PaymentStatus.ToString()
            })
            .ToListAsync();

        foreach (var row in rows)
        {
            var istDate = ToIstDateOnly(row.InvoiceDate);
            row.AgeDays = Math.Max(0, invoiceDateUpTo.DayNumber - istDate.DayNumber);
        }

        return new OutstandingReportDto
        {
            InvoiceDateUpTo = invoiceDateUpTo,
            TotalDue = RoundMoney(summary?.TotalDue ?? 0m),
            CustomerSubtotals = customerSubtotals,
            Invoices = new PagedResultDto<OutstandingInvoiceRowDto>
            {
                Items = rows,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            }
        };
    }

    public async Task<ReconciliationReportDto> GetReconciliationReportAsync(
        DateOnly fromDate,
        DateOnly toDate,
        DateTime utcStart,
        DateTime utcEndExclusive)
    {
        var finalizedAgg = await _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.InvoiceDate >= utcStart &&
                x.InvoiceDate < utcEndExclusive)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                GrandTotal = g.Sum(x => x.GrandTotal)
            })
            .FirstOrDefaultAsync();

        var paymentsReceivedTotal = await _dbContext.Payments
            .AsNoTracking()
            .Where(x => x.PaymentDate >= utcStart && x.PaymentDate < utcEndExclusive)
            .SumAsync(x => (decimal?)x.Amount) ?? 0m;

        var paymentsReversedTotal = await _dbContext.Payments
            .AsNoTracking()
            .Where(x =>
                x.Status == PaymentRecordStatus.Reversed &&
                x.ReversedAtUtc.HasValue &&
                x.ReversedAtUtc.Value >= utcStart &&
                x.ReversedAtUtc.Value < utcEndExclusive)
            .SumAsync(x => (decimal?)x.Amount) ?? 0m;

        var outstandingNowOnInvoicesUpToRangeEnd = await _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.InvoiceDate < utcEndExclusive &&
                x.GrandTotal > x.PaidAmount)
            .SumAsync(x => (decimal?)(x.GrandTotal - x.PaidAmount)) ?? 0m;

        var paymentMismatchesRaw = await _dbContext.Invoices
            .AsNoTracking()
            .Select(inv => new
            {
                inv.Id,
                inv.InvoiceNumber,
                inv.Status,
                inv.PaidAmount,
                ReceivedSum = inv.Payments
                    .Where(p => p.Status == PaymentRecordStatus.Received)
                    .Sum(p => (decimal?)p.Amount) ?? 0m
            })
            .Where(x => x.PaidAmount != x.ReceivedSum)
            .OrderBy(x => x.Id)
            .ToListAsync();

        var paymentMismatches = paymentMismatchesRaw
            .Select(x => new InvoicePaymentMismatchDto
            {
                InvoiceId = x.Id,
                InvoiceNumber = x.InvoiceNumber,
                Status = x.Status.ToString(),
                RecordedPaidAmount = RoundMoney(x.PaidAmount),
                SumOfReceivedPayments = RoundMoney(x.ReceivedSum),
                Difference = RoundMoney(x.PaidAmount - x.ReceivedSum)
            })
            .Where(x => x.Difference != 0m)
            .ToList();

        var stockMismatches = await _dbContext.Items
            .AsNoTracking()
            .Select(item => new
            {
                item.Id,
                item.Code,
                item.Name,
                item.CurrentStock,
                LatestBalance = _dbContext.StockLedgers
                    .Where(l => l.ItemId == item.Id)
                    .OrderByDescending(l => l.CreatedAtUtc)
                    .ThenByDescending(l => l.Id)
                    .Select(l => (int?)l.BalanceAfter)
                    .FirstOrDefault() ?? 0
            })
            .Where(x => x.CurrentStock != x.LatestBalance)
            .OrderBy(x => x.Id)
            .Select(x => new ItemStockMismatchDto
            {
                ItemId = x.Id,
                Code = x.Code,
                Name = x.Name,
                CurrentStock = x.CurrentStock,
                LatestLedgerBalanceAfter = x.LatestBalance
            })
            .ToListAsync();

        var receivedRounded = RoundMoney(paymentsReceivedTotal);
        var reversedRounded = RoundMoney(paymentsReversedTotal);

        return new ReconciliationReportDto
        {
            FromDate = fromDate,
            ToDate = toDate,
            FinalizedInvoiceCount = finalizedAgg?.Count ?? 0,
            FinalizedGrandTotal = RoundMoney(finalizedAgg?.GrandTotal ?? 0m),
            PaymentsReceivedTotal = receivedRounded,
            PaymentsReversedTotal = reversedRounded,
            NetPaymentsTotal = RoundMoney(receivedRounded - reversedRounded),
            OutstandingNowOnInvoicesUpToRangeEnd = RoundMoney(outstandingNowOnInvoicesUpToRangeEnd),
            PaymentCheckPassed = paymentMismatches.Count == 0,
            PaymentMismatches = paymentMismatches,
            StockCheckPassed = stockMismatches.Count == 0,
            StockMismatches = stockMismatches
        };
    }

    public async Task<DashboardDto> GetDashboardAsync(
        DateOnly todayIst,
        DateTime utcTodayStart,
        DateTime utcTomorrowStart,
        DateTime utcMonthStart,
        DateTime utcLast30DaysStart)
    {
        var todaySales = await _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.InvoiceDate >= utcTodayStart &&
                x.InvoiceDate < utcTomorrowStart)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Total = g.Sum(x => x.GrandTotal)
            })
            .FirstOrDefaultAsync();

        var monthSalesTotal = await _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.InvoiceDate >= utcMonthStart &&
                x.InvoiceDate < utcTomorrowStart)
            .SumAsync(x => (decimal?)x.GrandTotal) ?? 0m;

        var totalOutstanding = await _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.GrandTotal > x.PaidAmount)
            .SumAsync(x => (decimal?)(x.GrandTotal - x.PaidAmount)) ?? 0m;

        var lowStockCount = await _dbContext.Items
            .AsNoTracking()
            .CountAsync(x => x.IsActive && x.CurrentStock <= x.ReorderLevel);

        var last30DaysRaw = await _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.InvoiceDate >= utcLast30DaysStart &&
                x.InvoiceDate < utcTomorrowStart)
            .GroupBy(x => new
            {
                Year = x.InvoiceDate.AddMinutes(IstOffsetMinutes).Year,
                Month = x.InvoiceDate.AddMinutes(IstOffsetMinutes).Month,
                Day = x.InvoiceDate.AddMinutes(IstOffsetMinutes).Day
            })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                g.Key.Day,
                GrandTotal = g.Sum(x => x.GrandTotal)
            })
            .ToListAsync();

        var salesByDay = last30DaysRaw.ToDictionary(
            x => new DateOnly(x.Year, x.Month, x.Day),
            x => RoundMoney(x.GrandTotal));

        var startDate = todayIst.AddDays(-29);
        var last30DaysSales = new List<DailySalesPointDto>(30);
        for (var i = 0; i < 30; i++)
        {
            var date = startDate.AddDays(i);
            last30DaysSales.Add(new DailySalesPointDto
            {
                Date = date,
                GrandTotal = salesByDay.GetValueOrDefault(date, 0m)
            });
        }

        var topItemsRaw = await _dbContext.InvoiceItems
            .AsNoTracking()
            .Where(x =>
                x.Invoice != null &&
                x.Invoice.Status == InvoiceStatus.Finalized &&
                x.Invoice.InvoiceDate >= utcMonthStart &&
                x.Invoice.InvoiceDate < utcTomorrowStart)
            .GroupBy(x => new
            {
                x.ItemId,
                Code = x.Item != null ? x.Item.Code : string.Empty,
                Name = x.Item != null ? x.Item.Name : string.Empty
            })
            .Select(g => new TopSellingItemDto
            {
                ItemId = g.Key.ItemId,
                Code = g.Key.Code,
                Name = g.Key.Name,
                QuantitySold = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.LineTotal)
            })
            .OrderByDescending(x => x.QuantitySold)
            .ThenBy(x => x.ItemId)
            .Take(5)
            .ToListAsync();

        foreach (var item in topItemsRaw)
        {
            item.Revenue = RoundMoney(item.Revenue);
        }

        return new DashboardDto
        {
            TodaySalesTotal = RoundMoney(todaySales?.Total ?? 0m),
            TodayInvoiceCount = todaySales?.Count ?? 0,
            ThisMonthSalesTotal = RoundMoney(monthSalesTotal),
            TotalOutstanding = RoundMoney(totalOutstanding),
            LowStockCount = lowStockCount,
            Last30DaysSales = last30DaysSales,
            TopItemsThisMonth = topItemsRaw
        };
    }

    public Task<int> CountSalesReportRowsAsync(DateTime utcStart, DateTime utcEndExclusive, int? customerId)
        => BuildSalesFinalizedQuery(utcStart, utcEndExclusive, customerId).CountAsync();

    public async Task<SalesReportExportData> GetSalesReportExportAsync(
        DateTime utcStart,
        DateTime utcEndExclusive,
        int? customerId)
    {
        var finalizedQuery = BuildSalesFinalizedQuery(utcStart, utcEndExclusive, customerId);

        var summary = await finalizedQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                SubTotal = g.Sum(x => x.SubTotal),
                CgstTotal = g.Sum(x => x.CgstTotal),
                SgstTotal = g.Sum(x => x.SgstTotal),
                IgstTotal = g.Sum(x => x.IgstTotal),
                GrandTotal = g.Sum(x => x.GrandTotal)
            })
            .FirstOrDefaultAsync();

        var rows = await finalizedQuery
            .OrderByDescending(x => x.InvoiceDate)
            .ThenByDescending(x => x.Id)
            .Select(x => new SalesReportRowDto
            {
                Id = x.Id,
                InvoiceNumber = x.InvoiceNumber ?? string.Empty,
                InvoiceDate = x.InvoiceDate,
                CustomerId = x.CustomerId,
                CustomerName = x.Customer != null ? x.Customer.Name : string.Empty,
                SubTotal = x.SubTotal,
                CgstTotal = x.CgstTotal,
                SgstTotal = x.SgstTotal,
                IgstTotal = x.IgstTotal,
                GrandTotal = x.GrandTotal,
                PaymentStatus = x.PaymentStatus.ToString()
            })
            .ToListAsync();

        return new SalesReportExportData
        {
            Summary = new SalesSummaryDto
            {
                InvoiceCount = summary?.Count ?? 0,
                SubTotal = RoundMoney(summary?.SubTotal ?? 0m),
                CgstTotal = RoundMoney(summary?.CgstTotal ?? 0m),
                SgstTotal = RoundMoney(summary?.SgstTotal ?? 0m),
                IgstTotal = RoundMoney(summary?.IgstTotal ?? 0m),
                GrandTotal = RoundMoney(summary?.GrandTotal ?? 0m)
            },
            Rows = rows
        };
    }

    public Task<int> CountStockReportRowsAsync(int? categoryId, string? search, bool? isActive)
        => BuildStockQuery(categoryId, search, isActive).CountAsync();

    public async Task<StockReportExportData> GetStockReportExportAsync(
        int? categoryId,
        string? search,
        bool? isActive)
    {
        var query = BuildStockQuery(categoryId, search, isActive);

        var summary = await query
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalUnits = g.Sum(x => (long)x.CurrentStock),
                TotalStockValue = g.Sum(x => x.CurrentStock * x.PurchasePrice)
            })
            .FirstOrDefaultAsync();

        var rows = await query
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Select(x => new StockReportRowDto
            {
                Id = x.Id,
                Code = x.Code,
                Name = x.Name,
                CategoryId = x.CategoryId,
                CategoryName = x.Category != null ? x.Category.Name : string.Empty,
                CurrentStock = x.CurrentStock,
                PurchasePrice = x.PurchasePrice,
                StockValue = x.CurrentStock * x.PurchasePrice,
                IsActive = x.IsActive
            })
            .ToListAsync();

        return new StockReportExportData
        {
            TotalUnits = summary?.TotalUnits ?? 0L,
            TotalStockValue = RoundMoney(summary?.TotalStockValue ?? 0m),
            Rows = rows
        };
    }

    public Task<int> CountLowStockReportRowsAsync()
        => BuildLowStockQuery().CountAsync();

    public async Task<IReadOnlyList<LowStockReportRowDto>> GetLowStockReportExportAsync()
    {
        var items = await ProjectLowStockRows(BuildLowStockQuery()).ToListAsync();
        RoundEstimatedRestockCosts(items);
        return items;
    }

    public Task<int> CountOutstandingReportRowsAsync(DateTime utcEndExclusive, int? customerId)
        => BuildOutstandingQuery(utcEndExclusive, customerId).CountAsync();

    public async Task<OutstandingReportExportData> GetOutstandingReportExportAsync(
        DateOnly invoiceDateUpTo,
        DateTime utcEndExclusive,
        int? customerId)
    {
        var query = BuildOutstandingQuery(utcEndExclusive, customerId);

        var summary = await query
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalDue = g.Sum(x => x.GrandTotal - x.PaidAmount)
            })
            .FirstOrDefaultAsync();

        var rows = await query
            .OrderBy(x => x.InvoiceDate)
            .ThenBy(x => x.Id)
            .Select(x => new OutstandingInvoiceRowDto
            {
                Id = x.Id,
                InvoiceNumber = x.InvoiceNumber ?? string.Empty,
                InvoiceDate = x.InvoiceDate,
                CustomerId = x.CustomerId,
                CustomerName = x.Customer != null ? x.Customer.Name : string.Empty,
                GrandTotal = x.GrandTotal,
                PaidAmount = x.PaidAmount,
                AmountDue = x.GrandTotal - x.PaidAmount,
                PaymentStatus = x.PaymentStatus.ToString()
            })
            .ToListAsync();

        foreach (var row in rows)
        {
            var istDate = ToIstDateOnly(row.InvoiceDate);
            row.AgeDays = Math.Max(0, invoiceDateUpTo.DayNumber - istDate.DayNumber);
        }

        return new OutstandingReportExportData
        {
            TotalDue = RoundMoney(summary?.TotalDue ?? 0m),
            Rows = rows
        };
    }

    private IQueryable<Invoice> BuildSalesFinalizedQuery(DateTime utcStart, DateTime utcEndExclusive, int? customerId)
    {
        var query = _dbContext.Invoices
            .AsNoTracking()
            .Where(x => x.Status == InvoiceStatus.Finalized && x.InvoiceDate >= utcStart && x.InvoiceDate < utcEndExclusive);

        if (customerId.HasValue)
        {
            query = query.Where(x => x.CustomerId == customerId.Value);
        }

        return query;
    }

    private IQueryable<Item> BuildStockQuery(int? categoryId, string? search, bool? isActive)
    {
        var query = _dbContext.Items.AsNoTracking().AsQueryable();

        if (categoryId.HasValue)
        {
            query = query.Where(x => x.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }

        if (isActive.HasValue)
        {
            query = query.Where(x => x.IsActive == isActive.Value);
        }

        return query;
    }

    private IQueryable<Item> BuildLowStockQuery()
        => _dbContext.Items
            .AsNoTracking()
            .Where(x => x.IsActive && x.CurrentStock <= x.ReorderLevel);

    private static IQueryable<LowStockReportRowDto> ProjectLowStockRows(IQueryable<Item> query)
        => query
            .OrderByDescending(x => x.ReorderLevel - x.CurrentStock)
            .ThenBy(x => x.Name)
            .ThenBy(x => x.Id)
            .Select(x => new LowStockReportRowDto
            {
                Id = x.Id,
                Code = x.Code,
                Name = x.Name,
                CategoryName = x.Category != null ? x.Category.Name : string.Empty,
                CurrentStock = x.CurrentStock,
                ReorderLevel = x.ReorderLevel,
                Shortfall = x.ReorderLevel - x.CurrentStock,
                PurchasePrice = x.PurchasePrice,
                EstimatedRestockCost = (x.ReorderLevel - x.CurrentStock) * x.PurchasePrice
            });

    private static void RoundEstimatedRestockCosts(IEnumerable<LowStockReportRowDto> rows)
    {
        foreach (var row in rows)
        {
            row.EstimatedRestockCost = RoundMoney(row.EstimatedRestockCost);
        }
    }

    private IQueryable<Invoice> BuildOutstandingQuery(DateTime utcEndExclusive, int? customerId)
    {
        var query = _dbContext.Invoices
            .AsNoTracking()
            .Where(x =>
                x.Status == InvoiceStatus.Finalized &&
                x.InvoiceDate < utcEndExclusive &&
                x.GrandTotal > x.PaidAmount);

        if (customerId.HasValue)
        {
            query = query.Where(x => x.CustomerId == customerId.Value);
        }

        return query;
    }

    private static decimal RoundMoney(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static DateOnly ToIstDateOnly(DateTime utcDate)
    {
        var normalized = utcDate.Kind switch
        {
            DateTimeKind.Utc => utcDate,
            DateTimeKind.Local => utcDate.ToUniversalTime(),
            _ => DateTime.SpecifyKind(utcDate, DateTimeKind.Utc)
        };
        return DateOnly.FromDateTime(normalized.AddMinutes(IstOffsetMinutes));
    }
}
