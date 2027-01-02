using ClosedXML.Excel;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Auth;
using BillingApp.Core.DTOs.Invoices;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.DTOs.Purchases;
using BillingApp.Core.DTOs.Reports;
using BillingApp.Core.Entities;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BillingApp.Tests;

public class ReportsTests : IClassFixture<BillingAppWebFactory>
{
    private readonly BillingAppWebFactory _factory;

    public ReportsTests(BillingAppWebFactory factory)
    {
        _factory = factory;
    }

    private static async Task<HttpClient> CreateAuthorizedClientAsync(
        BillingAppWebFactory factory,
        string email,
        string password)
    {
        var client = factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = email,
            Password = password
        });
        loginResponse.EnsureSuccessStatusCode();

        var loginBody = await loginResponse.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(loginBody);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", loginBody.Token);
        return client;
    }

    private static async Task EnsureBusinessProfileAsync(HttpClient adminClient, string stateCode = "27")
    {
        var res = await adminClient.PutAsJsonAsync("/api/business-profile", new UpdateBusinessProfileDto
        {
            Name = "Proazure Billing Pvt Ltd",
            StateCode = stateCode,
            Gstin = "27AAACP1234A1Z5",
            Address = "Mumbai, MH"
        });
        res.EnsureSuccessStatusCode();
    }

    private static async Task<(CustomerDto Customer, ItemDto Item, CategoryDto Category)> SetupCustomerAndStockedItemAsync(
        HttpClient adminClient,
        string suffix,
        int initialStock = 20,
        int reorderLevel = 5,
        decimal purchasePrice = 20m,
        decimal salePrice = 33.33m,
        decimal taxRatePercent = 5m,
        bool isActive = true)
    {
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerDto
        {
            Name = $"RepCust-{suffix}",
            StateCode = "27"
        });
        custRes.EnsureSuccessStatusCode();
        var customer = (await custRes.Content.ReadFromJsonAsync<CustomerDto>())!;

        var supRes = await adminClient.PostAsJsonAsync("/api/suppliers", new CreateSupplierDto
        {
            Name = $"RepSup-{suffix}",
            StateCode = "27"
        });
        supRes.EnsureSuccessStatusCode();
        var supplier = (await supRes.Content.ReadFromJsonAsync<SupplierDto>())!;

        var catRes = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryDto
        {
            Name = $"RepCat-{suffix}"
        });
        catRes.EnsureSuccessStatusCode();
        var category = (await catRes.Content.ReadFromJsonAsync<CategoryDto>())!;

        var taxRes = await adminClient.PostAsJsonAsync("/api/tax-rates", new CreateTaxRateDto
        {
            Name = $"RepGST-{suffix}",
            RatePercent = taxRatePercent
        });
        taxRes.EnsureSuccessStatusCode();
        var taxRate = (await taxRes.Content.ReadFromJsonAsync<TaxRateDto>())!;

        var itemRes = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"REP-{suffix}",
            Name = $"Report Item {suffix}",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = purchasePrice,
            SalePrice = salePrice,
            ReorderLevel = reorderLevel
        });
        itemRes.EnsureSuccessStatusCode();
        var item = (await itemRes.Content.ReadFromJsonAsync<ItemDto>())!;

        if (initialStock > 0)
        {
            var purRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
            {
                SupplierId = supplier.Id,
                SupplierInvoiceNumber = $"PUR-{suffix}",
                PurchaseDate = DateTime.UtcNow,
                Items =
                [
                    new SavePurchaseItemDto
                    {
                        ItemId = item.Id,
                        Quantity = initialStock,
                        UnitPrice = purchasePrice
                    }
                ]
            });
            purRes.EnsureSuccessStatusCode();
            var purchase = (await purRes.Content.ReadFromJsonAsync<PurchaseDto>())!;

            var recRes = await adminClient.PostAsJsonAsync($"/api/purchases/{purchase.Id}/post", new RowVersionRequestDto
            {
                RowVersion = purchase.RowVersion
            });
            recRes.EnsureSuccessStatusCode();
        }

        if (!isActive)
        {
            var getItem = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
            Assert.NotNull(getItem);
            var deactRes = await adminClient.PostAsJsonAsync($"/api/items/{item.Id}/deactivate", new RowVersionRequestDto
            {
                RowVersion = getItem.RowVersion
            });
            deactRes.EnsureSuccessStatusCode();
        }

        var updatedItem = (await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}"))!;
        return (customer, updatedItem, category);
    }

    private static async Task<InvoiceDto> CreateAndFinalizeInvoiceAsync(
        HttpClient client,
        int customerId,
        int itemId,
        int quantity,
        decimal unitPrice,
        string keySuffix)
    {
        var createRes = await client.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customerId,
            InvoiceDate = DateTime.UtcNow,
            IdempotencyKey = $"rep-inv-{keySuffix}-{Guid.NewGuid():N}",
            Items =
            [
                new SaveInvoiceItemDto
                {
                    ItemId = itemId,
                    Quantity = quantity,
                    UnitPrice = unitPrice
                }
            ]
        });
        createRes.EnsureSuccessStatusCode();
        var draft = (await createRes.Content.ReadFromJsonAsync<InvoiceDto>())!;

        var finRes = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/finalize", new RowVersionRequestDto
        {
            RowVersion = draft.RowVersion
        });
        finRes.EnsureSuccessStatusCode();
        return (await finRes.Content.ReadFromJsonAsync<InvoiceDto>())!;
    }

    [Fact]
    public async Task SalesReport_ExcludesDraftAndCancelled_ReportsCancelledSeparately_AndMatchesAwkwardTotals()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();
        var admin = await CreateAuthorizedClientAsync(factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(admin);

        var (customer, item, _) = await SetupCustomerAndStockedItemAsync(
            admin, "S1", initialStock: 30, salePrice: 33.33m, taxRatePercent: 5m);

        // Finalized invoice: 33.33 x 3 = 99.99; CGST 2.50, SGST 2.50, GrandTotal 104.99
        var inv1 = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 3, 33.33m, "s1-f1");
        Assert.Equal(99.99m, inv1.SubTotal);
        Assert.Equal(2.50m, inv1.CgstTotal);
        Assert.Equal(2.50m, inv1.SgstTotal);
        Assert.Equal(104.99m, inv1.GrandTotal);

        // Cancelled invoice: 33.33 x 2 = 66.66; CGST 1.67, SGST 1.67, GrandTotal 70.00
        var invCancel = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 2, 33.33m, "s1-c1");
        var cancelRes = await admin.PostAsJsonAsync($"/api/invoices/{invCancel.Id}/cancel", new CancelInvoiceDto
        {
            Reason = "Test cancellation",
            RowVersion = invCancel.RowVersion
        });
        cancelRes.EnsureSuccessStatusCode();

        // Draft invoice: should not appear in sales or cancelled
        var draftRes = await admin.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = DateTime.UtcNow,
            IdempotencyKey = $"rep-inv-draft-{Guid.NewGuid():N}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 1, UnitPrice = 33.33m }]
        });
        draftRes.EnsureSuccessStatusCode();

        var report = await admin.GetFromJsonAsync<SalesReportDto>("/api/reports/sales");
        Assert.NotNull(report);
        Assert.Equal(1, report.Summary.InvoiceCount);
        Assert.Equal(99.99m, report.Summary.SubTotal);
        Assert.Equal(2.50m, report.Summary.CgstTotal);
        Assert.Equal(2.50m, report.Summary.SgstTotal);
        Assert.Equal(0m, report.Summary.IgstTotal);
        Assert.Equal(104.99m, report.Summary.GrandTotal);
        Assert.Equal(1, report.Summary.CancelledInvoiceCount);
        Assert.Equal(invCancel.GrandTotal, report.Summary.CancelledGrandTotal);
        Assert.Single(report.Invoices.Items);
        Assert.Equal(inv1.Id, report.Invoices.Items[0].Id);
        Assert.Single(report.DailyTotals);
        Assert.Equal(104.99m, report.DailyTotals[0].GrandTotal);
    }

    [Fact]
    public async Task SalesReport_IstMidnightBoundaryAndExclusiveEnd_NoDoubleCounting()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();
        var admin = await CreateAuthorizedClientAsync(factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(admin);

        var (customer, item, _) = await SetupCustomerAndStockedItemAsync(
            admin, "IST", initialStock: 20, salePrice: 33.33m, taxRatePercent: 5m);

        var invDec31 = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 3, 33.33m, "ist-dec31");
        var invJan01 = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 1, 33.33m, "ist-jan01");

        // Set InvoiceDate directly in DB to test exact IST boundaries:
        // 2025-12-31 23:30 IST == 2025-12-31 18:00:00 UTC
        // 2026-01-01 00:30 IST == 2025-12-31 19:00:00 UTC
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var dbInvDec = await db.Invoices.FirstAsync(x => x.Id == invDec31.Id);
            var dbInvJan = await db.Invoices.FirstAsync(x => x.Id == invJan01.Id);
            dbInvDec.InvoiceDate = new DateTime(2025, 12, 31, 18, 0, 0, DateTimeKind.Utc);
            dbInvJan.InvoiceDate = new DateTime(2025, 12, 31, 19, 0, 0, DateTimeKind.Utc);
            await db.SaveChangesAsync();
        }

        var decReport = await admin.GetFromJsonAsync<SalesReportDto>("/api/reports/sales?from=2025-12-31&to=2025-12-31");
        Assert.NotNull(decReport);
        Assert.Equal(1, decReport.Summary.InvoiceCount);
        Assert.Equal(invDec31.GrandTotal, decReport.Summary.GrandTotal);
        Assert.Single(decReport.DailyTotals);
        Assert.Equal(new DateOnly(2025, 12, 31), decReport.DailyTotals[0].Date);

        var janReport = await admin.GetFromJsonAsync<SalesReportDto>("/api/reports/sales?from=2026-01-01&to=2026-01-01");
        Assert.NotNull(janReport);
        Assert.Equal(1, janReport.Summary.InvoiceCount);
        Assert.Equal(invJan01.GrandTotal, janReport.Summary.GrandTotal);
        Assert.Single(janReport.DailyTotals);
        Assert.Equal(new DateOnly(2026, 1, 1), janReport.DailyTotals[0].Date);

        var combinedReport = await admin.GetFromJsonAsync<SalesReportDto>("/api/reports/sales?from=2025-12-31&to=2026-01-01");
        Assert.NotNull(combinedReport);
        Assert.Equal(2, combinedReport.Summary.InvoiceCount);
        Assert.Equal(
            decReport.Summary.GrandTotal + janReport.Summary.GrandTotal,
            combinedReport.Summary.GrandTotal);
        Assert.Equal(2, combinedReport.DailyTotals.Count);
    }

    [Fact]
    public async Task StockAndLowStockReports_ComputeStockValueAndIncludeEqualReorderLevel()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();
        var admin = await CreateAuthorizedClientAsync(factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);

        // Item 1: stock 5 == reorderLevel 5 (should be in low-stock with shortfall 0)
        var (_, item1, cat1) = await SetupCustomerAndStockedItemAsync(
            admin, "STK1", initialStock: 5, reorderLevel: 5, purchasePrice: 12.34m);
        // Item 2: stock 2 < reorderLevel 10 (should be in low-stock with shortfall 8)
        var (_, item2, _) = await SetupCustomerAndStockedItemAsync(
            admin, "STK2", initialStock: 2, reorderLevel: 10, purchasePrice: 50.00m);
        // Item 3: inactive, stock 0 <= reorderLevel 5 (should NOT be in low-stock)
        await SetupCustomerAndStockedItemAsync(
            admin, "STK3", initialStock: 0, reorderLevel: 5, purchasePrice: 10.00m, isActive: false);

        var stockReport = await admin.GetFromJsonAsync<StockReportDto>($"/api/reports/stock?categoryId={cat1.Id}");
        Assert.NotNull(stockReport);
        Assert.Equal(5, stockReport.TotalUnits);
        Assert.Equal(61.70m, stockReport.TotalStockValue);
        Assert.Single(stockReport.Items.Items);
        Assert.Equal(61.70m, stockReport.Items.Items[0].StockValue);

        var allActiveStock = await admin.GetFromJsonAsync<StockReportDto>("/api/reports/stock?isActive=true");
        Assert.NotNull(allActiveStock);
        Assert.Equal(7, allActiveStock.TotalUnits);
        Assert.Equal(161.70m, allActiveStock.TotalStockValue);

        var lowStock = await admin.GetFromJsonAsync<PagedResultDto<LowStockReportRowDto>>("/api/reports/low-stock");
        Assert.NotNull(lowStock);
        Assert.Equal(2, lowStock.TotalCount);
        Assert.Equal(item2.Id, lowStock.Items[0].Id);
        Assert.Equal(8, lowStock.Items[0].Shortfall);
        Assert.Equal(item1.Id, lowStock.Items[1].Id);
        Assert.Equal(0, lowStock.Items[1].Shortfall);
    }

    [Fact]
    public async Task OutstandingReport_ExcludesPaidAndCancelled_AndOrdersOldestFirst()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();
        var admin = await CreateAuthorizedClientAsync(factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(admin);

        var (customer, item, _) = await SetupCustomerAndStockedItemAsync(
            admin, "OUT", initialStock: 20, salePrice: 33.33m, taxRatePercent: 5m);

        var invOlder = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 3, 33.33m, "out-old");
        var invNewer = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 1, 33.33m, "out-new");
        var invPaid = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 1, 33.33m, "out-paid");
        var invCancelled = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 1, 33.33m, "out-can");

        // Pay invPaid in full
        var payRes = await admin.PostAsJsonAsync($"/api/invoices/{invPaid.Id}/payments", new CreatePaymentDto
        {
            Amount = invPaid.GrandTotal,
            Method = "Cash",
            PaymentDate = DateTime.UtcNow,
            InvoiceRowVersion = invPaid.RowVersion
        });
        payRes.EnsureSuccessStatusCode();

        // Cancel invCancelled
        var canRes = await admin.PostAsJsonAsync($"/api/invoices/{invCancelled.Id}/cancel", new CancelInvoiceDto
        {
            Reason = "Cancelled",
            RowVersion = invCancelled.RowVersion
        });
        canRes.EnsureSuccessStatusCode();

        // Make invOlder 5 days older than invNewer
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var dbOlder = await db.Invoices.FirstAsync(x => x.Id == invOlder.Id);
            dbOlder.InvoiceDate = dbOlder.InvoiceDate.AddDays(-5);
            await db.SaveChangesAsync();
        }

        var report = await admin.GetFromJsonAsync<OutstandingReportDto>("/api/reports/outstanding");
        Assert.NotNull(report);
        Assert.Equal(2, report.Invoices.TotalCount);
        Assert.Equal(invOlder.Id, report.Invoices.Items[0].Id);
        Assert.Equal(invNewer.Id, report.Invoices.Items[1].Id);
        Assert.Equal(5, report.Invoices.Items[0].AgeDays);
        Assert.Equal(invOlder.GrandTotal + invNewer.GrandTotal, report.TotalDue);
        Assert.Single(report.CustomerSubtotals);
        Assert.Equal(2, report.CustomerSubtotals[0].InvoiceCount);
    }

    [Fact]
    public async Task Reconciliation_PassesOnCleanData_AndFailsWhenCorrupted()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();
        var admin = await CreateAuthorizedClientAsync(factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(admin);

        var (customer, item, _) = await SetupCustomerAndStockedItemAsync(
            admin, "REC", initialStock: 10, salePrice: 33.33m, taxRatePercent: 5m);

        var inv = await CreateAndFinalizeInvoiceAsync(admin, customer.Id, item.Id, 3, 33.33m, "rec-1");
        var payRes = await admin.PostAsJsonAsync($"/api/invoices/{inv.Id}/payments", new CreatePaymentDto
        {
            Amount = 50.00m,
            Method = "Upi",
            PaymentDate = DateTime.UtcNow,
            InvoiceRowVersion = inv.RowVersion
        });
        payRes.EnsureSuccessStatusCode();

        var cleanReport = await admin.GetFromJsonAsync<ReconciliationReportDto>("/api/reports/reconciliation");
        Assert.NotNull(cleanReport);
        Assert.True(cleanReport.PaymentCheckPassed);
        Assert.True(cleanReport.StockCheckPassed);
        Assert.Empty(cleanReport.PaymentMismatches);
        Assert.Empty(cleanReport.StockMismatches);
        Assert.Equal(1, cleanReport.FinalizedInvoiceCount);
        Assert.Equal(inv.GrandTotal, cleanReport.FinalizedGrandTotal);
        Assert.Equal(50.00m, cleanReport.PaymentsReceivedTotal);
        Assert.Equal(0m, cleanReport.PaymentsReversedTotal);
        Assert.Equal(50.00m, cleanReport.NetPaymentsTotal);
        Assert.Equal(inv.GrandTotal - 50.00m, cleanReport.OutstandingNowOnInvoicesUpToRangeEnd);

        // Corrupt PaidAmount and CurrentStock directly in DB
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var dbInv = await db.Invoices.FirstAsync(x => x.Id == inv.Id);
            dbInv.PaidAmount = 10.00m;
            var dbItem = await db.Items.FirstAsync(x => x.Id == item.Id);
            dbItem.CurrentStock = 99;
            await db.SaveChangesAsync();
        }

        var failedReport = await admin.GetFromJsonAsync<ReconciliationReportDto>("/api/reports/reconciliation");
        Assert.NotNull(failedReport);
        Assert.False(failedReport.PaymentCheckPassed);
        Assert.False(failedReport.StockCheckPassed);
        Assert.Single(failedReport.PaymentMismatches);
        Assert.Equal(inv.Id, failedReport.PaymentMismatches[0].InvoiceId);
        Assert.Equal(10.00m, failedReport.PaymentMismatches[0].RecordedPaidAmount);
        Assert.Equal(50.00m, failedReport.PaymentMismatches[0].SumOfReceivedPayments);
        Assert.Single(failedReport.StockMismatches);
        Assert.Equal(item.Id, failedReport.StockMismatches[0].ItemId);
        Assert.Equal(99, failedReport.StockMismatches[0].CurrentStock);
        Assert.Equal(7, failedReport.StockMismatches[0].LatestLedgerBalanceAfter);
    }

    [Fact]
    public async Task Dashboard_MatchesOtherReports_AndBillingStaffCanReadAllReports()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();
        var admin = await CreateAuthorizedClientAsync(factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        var staff = await CreateAuthorizedClientAsync(factory, BillingAppWebFactory.StaffEmail, BillingAppWebFactory.StaffPassword);
        await EnsureBusinessProfileAsync(admin);

        var (customer, item, _) = await SetupCustomerAndStockedItemAsync(
            admin, "DSH", initialStock: 10, reorderLevel: 8, salePrice: 33.33m, taxRatePercent: 5m);

        await CreateAndFinalizeInvoiceAsync(staff, customer.Id, item.Id, 3, 33.33m, "dsh-1");

        var dashboard = await staff.GetFromJsonAsync<DashboardDto>("/api/reports/dashboard");
        var sales = await staff.GetFromJsonAsync<SalesReportDto>("/api/reports/sales");
        var outstanding = await staff.GetFromJsonAsync<OutstandingReportDto>("/api/reports/outstanding");
        var lowStock = await staff.GetFromJsonAsync<PagedResultDto<LowStockReportRowDto>>("/api/reports/low-stock");
        var stock = await staff.GetFromJsonAsync<StockReportDto>("/api/reports/stock");
        var recon = await staff.GetFromJsonAsync<ReconciliationReportDto>("/api/reports/reconciliation");

        Assert.NotNull(dashboard);
        Assert.NotNull(sales);
        Assert.NotNull(outstanding);
        Assert.NotNull(lowStock);
        Assert.NotNull(stock);
        Assert.NotNull(recon);

        Assert.Equal(sales.Summary.GrandTotal, dashboard.ThisMonthSalesTotal);
        Assert.Equal(sales.Summary.GrandTotal, dashboard.TodaySalesTotal);
        Assert.Equal(sales.Summary.InvoiceCount, dashboard.TodayInvoiceCount);
        Assert.Equal(outstanding.TotalDue, dashboard.TotalOutstanding);
        Assert.Equal(lowStock.TotalCount, dashboard.LowStockCount);
        Assert.Equal(30, dashboard.Last30DaysSales.Count);
        Assert.Single(dashboard.TopItemsThisMonth);
        Assert.Equal(item.Id, dashboard.TopItemsThisMonth[0].ItemId);
        Assert.Equal(3, dashboard.TopItemsThisMonth[0].QuantitySold);
    }

    [Fact]
    public async Task Reports_InvalidDateRanges_Return400()
    {
        var staff = await CreateAuthorizedClientAsync(_factory, BillingAppWebFactory.StaffEmail, BillingAppWebFactory.StaffPassword);

        var salesReversed = await staff.GetAsync("/api/reports/sales?from=2026-12-10&to=2026-12-01");
        Assert.Equal(HttpStatusCode.BadRequest, salesReversed.StatusCode);

        var reconReversed = await staff.GetAsync("/api/reports/reconciliation?from=2026-12-10&to=2026-12-01");
        Assert.Equal(HttpStatusCode.BadRequest, reconReversed.StatusCode);

        var tooLongRange = await staff.GetAsync("/api/reports/sales?from=2025-01-01&to=2026-01-05");
        Assert.Equal(HttpStatusCode.BadRequest, tooLongRange.StatusCode);
    }

    [Fact]
    public async Task SalesReportExport_AdminAndBillingStaff_CanExportExcel()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();

        var admin = await CreateAuthorizedClientAsync(
            factory,
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var staff = await CreateAuthorizedClientAsync(
            factory,
            BillingAppWebFactory.StaffEmail,
            BillingAppWebFactory.StaffPassword);

        var adminResponse = await admin.GetAsync("/api/reports/sales/export");
        var staffResponse = await staff.GetAsync("/api/reports/sales/export");

        Assert.True(
            adminResponse.StatusCode == HttpStatusCode.OK,
            $"Admin export failed: {(int)adminResponse.StatusCode} - {await adminResponse.Content.ReadAsStringAsync()}");

        Assert.True(
            staffResponse.StatusCode == HttpStatusCode.OK,
            $"Billing Staff export failed: {(int)staffResponse.StatusCode} - {await staffResponse.Content.ReadAsStringAsync()}");

        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            adminResponse.Content.Headers.ContentType?.MediaType);

        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            staffResponse.Content.Headers.ContentType?.MediaType);

        var adminFile = await adminResponse.Content.ReadAsByteArrayAsync();
        var staffFile = await staffResponse.Content.ReadAsByteArrayAsync();

        Assert.NotEmpty(adminFile);
        Assert.NotEmpty(staffFile);
    }

    [Fact]
    public async Task LowStockReport_ReturnsPurchasePriceAndEstimatedRestockCost()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();
        var admin = await CreateAuthorizedClientAsync(
            factory,
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        // Shortfall 8 * 50.00 = 400.00
        var (_, item1, _) = await SetupCustomerAndStockedItemAsync(
            admin, "RC1", initialStock: 2, reorderLevel: 10, purchasePrice: 50.00m);
        // Shortfall 0 * 12.34 = 0.00
        var (_, item2, _) = await SetupCustomerAndStockedItemAsync(
            admin, "RC2", initialStock: 5, reorderLevel: 5, purchasePrice: 12.34m);
        // Shortfall 1 * 10.025 = 10.025 -> 10.03 (MidpointRounding.AwayFromZero)
        var (_, item3, _) = await SetupCustomerAndStockedItemAsync(
            admin, "RC3", initialStock: 1, reorderLevel: 2, purchasePrice: 10.025m);

        var doc = await admin.GetFromJsonAsync<JsonDocument>("/api/reports/low-stock");
        Assert.NotNull(doc);

        var root = doc.RootElement;
        Assert.Equal(3, root.GetProperty("totalCount").GetInt32());

        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());

        var rowById = items.EnumerateArray().ToDictionary(x => x.GetProperty("id").GetInt32());

        Assert.True(rowById[item1.Id].TryGetProperty("purchasePrice", out var price1), "Missing purchasePrice on LowStockReportRowDto.");
        Assert.True(rowById[item1.Id].TryGetProperty("estimatedRestockCost", out var cost1), "Missing estimatedRestockCost on LowStockReportRowDto.");
        Assert.Equal(50.00m, price1.GetDecimal());
        Assert.Equal(400.00m, cost1.GetDecimal());
        Assert.Equal(8, rowById[item1.Id].GetProperty("shortfall").GetInt32());

        Assert.True(rowById[item2.Id].TryGetProperty("purchasePrice", out var price2), "Missing purchasePrice on LowStockReportRowDto.");
        Assert.True(rowById[item2.Id].TryGetProperty("estimatedRestockCost", out var cost2), "Missing estimatedRestockCost on LowStockReportRowDto.");
        Assert.Equal(12.34m, price2.GetDecimal());
        Assert.Equal(0.00m, cost2.GetDecimal());
        Assert.Equal(0, rowById[item2.Id].GetProperty("shortfall").GetInt32());

        Assert.True(rowById[item3.Id].TryGetProperty("purchasePrice", out var price3), "Missing purchasePrice on LowStockReportRowDto.");
        Assert.True(rowById[item3.Id].TryGetProperty("estimatedRestockCost", out var cost3), "Missing estimatedRestockCost on LowStockReportRowDto.");
        Assert.Equal(10.03m, price3.GetDecimal());
        Assert.Equal(10.03m, cost3.GetDecimal());
        Assert.Equal(1, rowById[item3.Id].GetProperty("shortfall").GetInt32());
    }

    [Fact]
    public async Task LowStockReportExport_FooterShortfall_EqualsSumOfIndividualShortfalls()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();

        var admin = await CreateAuthorizedClientAsync(
            factory,
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        // Shortfall 8 * 20.00 = 160.00
        await SetupCustomerAndStockedItemAsync(
            admin,
            "LS1",
            initialStock: 2,
            reorderLevel: 10,
            purchasePrice: 20.00m);

        // Shortfall 3 * 15.50 = 46.50
        await SetupCustomerAndStockedItemAsync(
            admin,
            "LS2",
            initialStock: 1,
            reorderLevel: 4,
            purchasePrice: 15.50m);

        // Shortfall 0 * 99.99 = 0.00
        await SetupCustomerAndStockedItemAsync(
            admin,
            "LS3",
            initialStock: 5,
            reorderLevel: 5,
            purchasePrice: 99.99m);

        var response = await admin.GetAsync("/api/reports/low-stock/export");
        response.EnsureSuccessStatusCode();

        var fileBytes = await response.Content.ReadAsByteArrayAsync();

        using var stream = new MemoryStream(fileBytes);
        using var workbook = new XLWorkbook(stream);

        var worksheet = workbook.Worksheet("Low Stock");

        Assert.Equal("Est. Restock Cost", worksheet.Cell(2, 7).GetString());

        // Data starts at row 3, ordered by Shortfall descending (LS1: 8, LS2: 3, LS3: 0).
        Assert.Equal(160.00m, Convert.ToDecimal(worksheet.Cell(3, 7).GetDouble()));
        Assert.Equal("0.00", worksheet.Cell(3, 7).Style.NumberFormat.Format);

        Assert.Equal(46.50m, Convert.ToDecimal(worksheet.Cell(4, 7).GetDouble()));
        Assert.Equal("0.00", worksheet.Cell(4, 7).Style.NumberFormat.Format);

        Assert.Equal(0.00m, Convert.ToDecimal(worksheet.Cell(5, 7).GetDouble()));
        Assert.Equal("0.00", worksheet.Cell(5, 7).Style.NumberFormat.Format);

        // The totals row follows the data.
        var totalRow = worksheet.LastRowUsed()!.RowNumber();

        Assert.Equal(11, worksheet.Cell(totalRow, 6).GetValue<long>());
        Assert.Equal(206.50m, Convert.ToDecimal(worksheet.Cell(totalRow, 7).GetDouble()));
        Assert.Equal("0.00", worksheet.Cell(totalRow, 7).Style.NumberFormat.Format);
    }
}
