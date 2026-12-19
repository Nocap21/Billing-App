using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using BillingApp.Core.DTOs.Auth;
using BillingApp.Core.DTOs.Invoices;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.DTOs.Purchases;
using BillingApp.Core.DTOs.Reports;
using BillingApp.Infrastructure.Data;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig;

namespace BillingApp.Tests;

public class ExportsTests : IClassFixture<BillingAppWebFactory>
{
    private const string ExcelMimeType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly BillingAppWebFactory _factory;

    public ExportsTests(BillingAppWebFactory factory)
    {
        _factory = factory;
    }

    private static async Task<HttpClient> CreateAuthorizedClientAsync(
        WebApplicationFactory<Program> factory,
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

    private static async Task EnsureBusinessProfileAsync(HttpClient adminClient)
    {
        var res = await adminClient.PutAsJsonAsync("/api/business-profile", new UpdateBusinessProfileDto
        {
            Name = "Proazure Billing Pvt Ltd",
            StateCode = "27",
            Gstin = "27AAACP1234A1Z5",
            Address = "Mumbai, MH"
        });
        res.EnsureSuccessStatusCode();
    }

    private static async Task<(CustomerDto Customer, ItemDto Item)> SetupCustomerAndStockedItemAsync(
        HttpClient adminClient,
        string suffix,
        string? customerNameOverride = null,
        int stockQty = 20,
        int reorderLevel = 5,
        decimal purchasePrice = 100m,
        decimal salePrice = 250m)
    {
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerDto
        {
            Name = customerNameOverride ?? $"ExpCust-{suffix}",
            StateCode = "27",
            Address = "Pune, MH"
        });
        custRes.EnsureSuccessStatusCode();
        var customer = (await custRes.Content.ReadFromJsonAsync<CustomerDto>())!;

        var supRes = await adminClient.PostAsJsonAsync("/api/suppliers", new CreateSupplierDto
        {
            Name = $"ExpSup-{suffix}",
            StateCode = "27"
        });
        supRes.EnsureSuccessStatusCode();
        var supplier = (await supRes.Content.ReadFromJsonAsync<SupplierDto>())!;

        var catRes = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryDto
        {
            Name = $"ExpCat-{suffix}"
        });
        catRes.EnsureSuccessStatusCode();
        var category = (await catRes.Content.ReadFromJsonAsync<CategoryDto>())!;

        var taxRes = await adminClient.PostAsJsonAsync("/api/tax-rates", new CreateTaxRateDto
        {
            Name = $"GST18-{suffix}",
            RatePercent = 18m
        });
        taxRes.EnsureSuccessStatusCode();
        var taxRate = (await taxRes.Content.ReadFromJsonAsync<TaxRateDto>())!;

        var itemRes = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"EX-{suffix}",
            Name = $"Export Item {suffix}",
            HsnCode = "8471",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = purchasePrice,
            SalePrice = salePrice,
            ReorderLevel = reorderLevel
        });
        itemRes.EnsureSuccessStatusCode();
        var item = (await itemRes.Content.ReadFromJsonAsync<ItemDto>())!;

        var purchaseRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            SupplierInvoiceNumber = $"PUR-{suffix}",
            PurchaseDate = DateTime.UtcNow,
            Items =
            [
                new SavePurchaseItemDto
                {
                    ItemId = item.Id,
                    Quantity = stockQty,
                    UnitPrice = purchasePrice
                }
            ]
        });
        purchaseRes.EnsureSuccessStatusCode();
        var purchase = (await purchaseRes.Content.ReadFromJsonAsync<PurchaseDto>())!;

        var receiveRes = await adminClient.PostAsJsonAsync($"/api/purchases/{purchase.Id}/post", new RowVersionRequestDto
        {
            RowVersion = purchase.RowVersion
        });
        receiveRes.EnsureSuccessStatusCode();

        return (customer, item);
    }

    private static async Task<InvoiceDto> CreateInvoiceAsync(
        HttpClient client,
        int customerId,
        int itemId,
        int quantity = 2)
    {
        var createRes = await client.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customerId,
            InvoiceDate = DateTime.UtcNow,
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            Items =
            [
                new SaveInvoiceItemDto
                {
                    ItemId = itemId,
                    Quantity = quantity
                }
            ]
        });
        createRes.EnsureSuccessStatusCode();
        return (await createRes.Content.ReadFromJsonAsync<InvoiceDto>())!;
    }

    private static async Task<InvoiceDto> FinalizeInvoiceAsync(HttpClient client, InvoiceDto draft)
    {
        var res = await client.PostAsJsonAsync($"/api/invoices/{draft.Id}/finalize", new RowVersionRequestDto
        {
            RowVersion = draft.RowVersion
        });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<InvoiceDto>())!;
    }

    [Fact]
    public async Task PdfInvoice_CoversAuthStatusAndExtractedText()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var admin = await CreateAuthorizedClientAsync(_factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        var staff = await CreateAuthorizedClientAsync(_factory, BillingAppWebFactory.StaffEmail, BillingAppWebFactory.StaffPassword);
        var anon = _factory.CreateClient();

        await EnsureBusinessProfileAsync(admin);
        var (customer, item) = await SetupCustomerAndStockedItemAsync(admin, suffix);

        // Unauthenticated -> 401
        var unauthRes = await anon.GetAsync("/api/invoices/1/pdf");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthRes.StatusCode);

        // Unknown id -> 404
        var notFoundRes = await admin.GetAsync("/api/invoices/999999/pdf");
        Assert.Equal(HttpStatusCode.NotFound, notFoundRes.StatusCode);

        // Draft -> 409
        var draft = await CreateInvoiceAsync(admin, customer.Id, item.Id, 2);
        var draftRes = await admin.GetAsync($"/api/invoices/{draft.Id}/pdf");
        Assert.Equal(HttpStatusCode.Conflict, draftRes.StatusCode);

        // Finalized -> 200, application/pdf, %PDF, text contains invoice number, grand total, customer name
        var finalized = await FinalizeInvoiceAsync(admin, draft);
        var pdfRes = await staff.GetAsync($"/api/invoices/{finalized.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfRes.StatusCode);
        Assert.Equal("application/pdf", pdfRes.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", pdfRes.Headers.CacheControl?.ToString());
        Assert.Equal("attachment", pdfRes.Content.Headers.ContentDisposition?.DispositionType);

        var pdfBytes = await pdfRes.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 100);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdfBytes, 0, 4));

        using (var doc = PdfDocument.Open(pdfBytes))
        {
            var extractedText = string.Join("\n", doc.GetPages().Select(p => p.Text));
            var expectedTotalFormatted = finalized.GrandTotal.ToString("N2", CultureInfo.GetCultureInfo("en-IN"));

            Assert.Contains(finalized.InvoiceNumber!, extractedText);
            Assert.Contains(expectedTotalFormatted, extractedText);
            Assert.Contains(customer.Name, extractedText);
        }

        // Cancelled -> 200 and contains CANCELLED + reason
        var cancelRes = await admin.PostAsJsonAsync($"/api/invoices/{finalized.Id}/cancel", new CancelInvoiceDto
        {
            RowVersion = finalized.RowVersion,
            Reason = "Customer requested cancellation"
        });
        cancelRes.EnsureSuccessStatusCode();

        var cancelledPdfRes = await admin.GetAsync($"/api/invoices/{finalized.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, cancelledPdfRes.StatusCode);
        var cancelledBytes = await cancelledPdfRes.Content.ReadAsByteArrayAsync();
        using (var cancelledDoc = PdfDocument.Open(cancelledBytes))
        {
            var cancelledText = string.Join("\n", cancelledDoc.GetPages().Select(p => p.Text));
            Assert.Contains("CANCELLED", cancelledText);
            Assert.Contains("Customer requested cancellation", cancelledText);
            Assert.Contains("Amount Due: Rs. 0.00 (cancelled)", cancelledText);
        }
    }

    [Fact]
    public async Task ExcelExports_VerifyHeadersTotalsTypesFormulaInjectionAndFilters()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var admin = await CreateAuthorizedClientAsync(_factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(admin);

        // Customer A with formula-like name
        const string formulaName = "=1+1";
        var (customerA, itemA) = await SetupCustomerAndStockedItemAsync(
            admin, $"{suffix}A", customerNameOverride: formulaName, stockQty: 5, reorderLevel: 5);

        // Customer B for filter isolation
        var (customerB, itemB) = await SetupCustomerAndStockedItemAsync(
            admin, $"{suffix}B", stockQty: 10, reorderLevel: 2);

        // Finalized invoice for A (included in sales & outstanding)
        var draftA1 = await CreateInvoiceAsync(admin, customerA.Id, itemA.Id, 2);
        var invA1 = await FinalizeInvoiceAsync(admin, draftA1);

        // Cancelled invoice for A (must be excluded from sales export)
        var draftA2 = await CreateInvoiceAsync(admin, customerA.Id, itemA.Id, 1);
        var invA2 = await FinalizeInvoiceAsync(admin, draftA2);
        var cancelRes = await admin.PostAsJsonAsync($"/api/invoices/{invA2.Id}/cancel", new CancelInvoiceDto
        {
            RowVersion = invA2.RowVersion,
            Reason = "Cancelled for export test"
        });
        cancelRes.EnsureSuccessStatusCode();

        // Finalized invoice for B
        var draftB1 = await CreateInvoiceAsync(admin, customerB.Id, itemB.Id, 1);
        await FinalizeInvoiceAsync(admin, draftB1);

        // 1. Sales export filtered by customerA
        var salesJsonRes = await admin.GetAsync($"/api/reports/sales?customerId={customerA.Id}");
        salesJsonRes.EnsureSuccessStatusCode();
        var salesReport = (await salesJsonRes.Content.ReadFromJsonAsync<SalesReportDto>())!;

        var salesExportRes = await admin.GetAsync($"/api/reports/sales/export?customerId={customerA.Id}");
        Assert.Equal(HttpStatusCode.OK, salesExportRes.StatusCode);
        Assert.Equal(ExcelMimeType, salesExportRes.Content.Headers.ContentType?.MediaType);

        using (var ms = new MemoryStream(await salesExportRes.Content.ReadAsByteArrayAsync()))
        using (var wb = new XLWorkbook(ms))
        {
            var ws = wb.Worksheet(1);
            Assert.Equal("Invoice Number", ws.Cell(2, 1).GetString());
            Assert.Equal("Grand Total", ws.Cell(2, 8).GetString());

            // Only 1 finalized non-cancelled invoice for customerA
            Assert.Equal(invA1.InvoiceNumber, ws.Cell(3, 1).GetString());
            Assert.Equal(XLDataType.DateTime, ws.Cell(3, 2).DataType);

            // Formula injection check on customer name cell (row 3, col 3)
            var custCell = ws.Cell(3, 3);
            Assert.Equal(XLDataType.Text, custCell.DataType);
            Assert.False(custCell.HasFormula);
            Assert.Equal("=1+1", custCell.GetString());
            Assert.True(custCell.Style.IncludeQuotePrefix);

            // Money cell is numeric
            Assert.Equal(XLDataType.Number, ws.Cell(3, 8).DataType);

            // Totals row is at row 4
            Assert.StartsWith("Total", ws.Cell(4, 1).GetString());
            Assert.Equal(XLDataType.Number, ws.Cell(4, 8).DataType);
            Assert.Equal(salesReport.Summary.GrandTotal, Convert.ToDecimal(ws.Cell(4, 8).GetDouble()));
        }

        // 2. Stock export
        var stockJsonRes = await admin.GetAsync("/api/reports/stock");
        stockJsonRes.EnsureSuccessStatusCode();
        var stockReport = (await stockJsonRes.Content.ReadFromJsonAsync<StockReportDto>())!;

        var stockExportRes = await admin.GetAsync("/api/reports/stock/export");
        Assert.Equal(HttpStatusCode.OK, stockExportRes.StatusCode);
        Assert.Equal(ExcelMimeType, stockExportRes.Content.Headers.ContentType?.MediaType);

        using (var ms = new MemoryStream(await stockExportRes.Content.ReadAsByteArrayAsync()))
        using (var wb = new XLWorkbook(ms))
        {
            var ws = wb.Worksheet(1);
            Assert.Equal("Code", ws.Cell(2, 1).GetString());
            var lastRow = ws.LastRowUsed()!.RowNumber();
            Assert.Equal("Total", ws.Cell(lastRow, 1).GetString());
            Assert.Equal(stockReport.TotalUnits, Convert.ToInt64(ws.Cell(lastRow, 4).GetDouble()));
            Assert.Equal(stockReport.TotalStockValue, Convert.ToDecimal(ws.Cell(lastRow, 6).GetDouble()));
        }

        // 3. Outstanding export
        var outJsonRes = await admin.GetAsync($"/api/reports/outstanding?customerId={customerA.Id}");
        outJsonRes.EnsureSuccessStatusCode();
        var outReport = (await outJsonRes.Content.ReadFromJsonAsync<OutstandingReportDto>())!;

        var outExportRes = await admin.GetAsync($"/api/reports/outstanding/export?customerId={customerA.Id}");
        Assert.Equal(HttpStatusCode.OK, outExportRes.StatusCode);
        using (var ms = new MemoryStream(await outExportRes.Content.ReadAsByteArrayAsync()))
        using (var wb = new XLWorkbook(ms))
        {
            var ws = wb.Worksheet(1);
            Assert.Equal("Invoice Number", ws.Cell(2, 1).GetString());
            Assert.Equal(XLDataType.Number, ws.Cell(3, 6).DataType);
            var lastRow = ws.LastRowUsed()!.RowNumber();
            Assert.Equal("Total", ws.Cell(lastRow, 1).GetString());
            Assert.Equal(outReport.TotalDue, Convert.ToDecimal(ws.Cell(lastRow, 6).GetDouble()));
        }

        // 4. Low-stock export
        var lowStockExportRes = await admin.GetAsync("/api/reports/low-stock/export");
        Assert.Equal(HttpStatusCode.OK, lowStockExportRes.StatusCode);
        using (var ms = new MemoryStream(await lowStockExportRes.Content.ReadAsByteArrayAsync()))
        using (var wb = new XLWorkbook(ms))
        {
            var ws = wb.Worksheet(1);
            Assert.Equal("Code", ws.Cell(2, 1).GetString());
            var lastRow = ws.LastRowUsed()!.RowNumber();
            Assert.StartsWith("Total", ws.Cell(lastRow, 1).GetString());
        }

        // 5. Row limit exceeded -> 400
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Exports:MaxRows"] = "1"
                });
            });
        });
        var limitedAdmin = await CreateAuthorizedClientAsync(
            limitedFactory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        var limitRes = await limitedAdmin.GetAsync("/api/reports/stock/export");
        Assert.Equal(HttpStatusCode.BadRequest, limitRes.StatusCode);
    }

    [Fact]
    public async Task PdfInvoice_GrandTotalAbove99Crore_FallsBackForAmountInWords()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var admin = await CreateAuthorizedClientAsync(_factory, BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(admin);
        var (customer, item) = await SetupCustomerAndStockedItemAsync(admin, suffix);

        var draft = await CreateInvoiceAsync(admin, customer.Id, item.Id, 1);
        var finalized = await FinalizeInvoiceAsync(admin, draft);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var invoice = await db.Invoices.FindAsync(finalized.Id);
            Assert.NotNull(invoice);
            invoice.GrandTotal = 1_000_000_000.00m;
            await db.SaveChangesAsync();
        }

        var pdfRes = await admin.GetAsync($"/api/invoices/{finalized.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfRes.StatusCode);
        var pdfBytes = await pdfRes.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdfBytes, 0, 4));

        using var doc = PdfDocument.Open(pdfBytes);
        var extractedText = string.Join("\n", doc.GetPages().Select(p => p.Text));
        Assert.Contains("not available", extractedText);
    }
}
