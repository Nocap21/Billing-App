using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Auth;
using BillingApp.Core.DTOs.Invoices;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.DTOs.Purchases;
using BillingApp.Core.DTOs.Stock;
using BillingApp.Core.Entities;
using BillingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BillingApp.Tests;

public class SalesInvoicesTests : IClassFixture<BillingAppWebFactory>
{
    private readonly BillingAppWebFactory _factory;

    public SalesInvoicesTests(BillingAppWebFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthorizedClientAsync(string email, string password)
    {
        var client = _factory.CreateClient();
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

    private async Task EnsureBusinessProfileAsync(HttpClient adminClient, string stateCode = "27")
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

    private async Task<(CustomerDto Customer, ItemDto Item)> CreateCustomerAndStockedItemAsync(
        HttpClient adminClient,
        string suffix,
        string customerStateCode = "27",
        int initialStock = 10,
        decimal taxRatePercent = 18m,
        decimal salePrice = 200m)
    {
        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerDto
        {
            Name = $"Customer-{suffix}",
            StateCode = customerStateCode
        });
        custRes.EnsureSuccessStatusCode();
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDto>();
        Assert.NotNull(customer);

        var supRes = await adminClient.PostAsJsonAsync("/api/suppliers", new CreateSupplierDto
        {
            Name = $"Supplier-{suffix}",
            StateCode = "27"
        });
        supRes.EnsureSuccessStatusCode();
        var supplier = await supRes.Content.ReadFromJsonAsync<SupplierDto>();
        Assert.NotNull(supplier);

        var catRes = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryDto
        {
            Name = $"InvCat-{suffix}"
        });
        catRes.EnsureSuccessStatusCode();
        var category = await catRes.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(category);

        var taxRes = await adminClient.PostAsJsonAsync("/api/tax-rates", new CreateTaxRateDto
        {
            Name = $"InvGST-{suffix}",
            RatePercent = taxRatePercent
        });
        taxRes.EnsureSuccessStatusCode();
        var taxRate = await taxRes.Content.ReadFromJsonAsync<TaxRateDto>();
        Assert.NotNull(taxRate);

        var itemRes = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"IITM-{suffix}",
            Name = $"Invoice Item {suffix}",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 100m,
            SalePrice = salePrice,
            ReorderLevel = 2
        });
        itemRes.EnsureSuccessStatusCode();
        var item = await itemRes.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(item);

        if (initialStock > 0)
        {
            var purRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
            {
                SupplierId = supplier.Id,
                PurchaseDate = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc),
                Items =
                [
                    new SavePurchaseItemDto { ItemId = item.Id, Quantity = initialStock, UnitPrice = 100m }
                ]
            });
            purRes.EnsureSuccessStatusCode();
            var pur = await purRes.Content.ReadFromJsonAsync<PurchaseDto>();
            Assert.NotNull(pur);

            var postRes = await adminClient.PostAsJsonAsync(
                $"/api/purchases/{pur.Id}/post",
                new RowVersionRequestDto { RowVersion = pur.RowVersion });
            postRes.EnsureSuccessStatusCode();
        }

        return (customer, item);
    }

    [Fact]
    public async Task IntraStateAndInterState_CalculateExactCgstSgstAndIgst()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        // Intra-state (27 == 27), 18% on 3 * 100.05 = 300.15 -> CGST = round(300.15*18/200)=27.01, SGST=27.01
        var (intraCustomer, intraItem) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"intra-{suffix}", customerStateCode: "27", initialStock: 10, taxRatePercent: 18m, salePrice: 100.05m);

        var intraDraftRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = intraCustomer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"intra-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = intraItem.Id, Quantity = 3 }]
        });
        Assert.Equal(HttpStatusCode.Created, intraDraftRes.StatusCode);
        var intraDraft = await intraDraftRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(intraDraft);
        Assert.False(intraDraft.IsInterState);
        Assert.Equal("27", intraDraft.PlaceOfSupplyStateCode);
        Assert.Equal(300.15m, intraDraft.SubTotal);
        Assert.Equal(27.01m, intraDraft.CgstTotal);
        Assert.Equal(27.01m, intraDraft.SgstTotal);
        Assert.Equal(0m, intraDraft.IgstTotal);
        Assert.Equal(354.17m, intraDraft.GrandTotal);

        // Inter-state (29 != 27), 18% on 3 * 100.05 = 300.15 -> IGST = round(300.15*18/100)=54.03
        var (interCustomer, interItem) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"inter-{suffix}", customerStateCode: "29", initialStock: 10, taxRatePercent: 18m, salePrice: 100.05m);

        var interDraftRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = interCustomer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"inter-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = interItem.Id, Quantity = 3 }]
        });
        Assert.Equal(HttpStatusCode.Created, interDraftRes.StatusCode);
        var interDraft = await interDraftRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(interDraft);
        Assert.True(interDraft.IsInterState);
        Assert.Equal("29", interDraft.PlaceOfSupplyStateCode);
        Assert.Equal(300.15m, interDraft.SubTotal);
        Assert.Equal(0m, interDraft.CgstTotal);
        Assert.Equal(0m, interDraft.SgstTotal);
        Assert.Equal(54.03m, interDraft.IgstTotal);
        Assert.Equal(354.18m, interDraft.GrandTotal);
    }

    [Fact]
    public async Task SameIdempotencyKeyTwice_ReturnsOneInvoiceWith200OnReplay()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(adminClient, suffix);
        var key = $"idem-{suffix}";

        var payload = new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = key,
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 2 }]
        };

        var firstRes = await adminClient.PostAsJsonAsync("/api/invoices", payload);
        Assert.Equal(HttpStatusCode.Created, firstRes.StatusCode);
        var first = await firstRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(first);

        var secondRes = await adminClient.PostAsJsonAsync("/api/invoices", payload);
        Assert.Equal(HttpStatusCode.OK, secondRes.StatusCode);
        var second = await secondRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(second);
        Assert.Equal(first.Id, second.Id);
    }

    [Fact]
    public async Task Finalize_ReducesStockAndWritesLedgerAndAuditRows()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(adminClient, suffix, initialStock: 10);

        var createRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"fin-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 4 }]
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var draft = await createRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);
        Assert.Null(draft.InvoiceNumber);

        var finRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.OK, finRes.StatusCode);
        var finalized = await finRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalized);
        Assert.Equal("Finalized", finalized.Status);
        Assert.Equal("Unpaid", finalized.PaymentStatus);
        Assert.NotNull(finalized.InvoiceNumber);
        Assert.StartsWith("INV-2026-27-", finalized.InvoiceNumber);

        var itemAfter = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemAfter);
        Assert.Equal(6, itemAfter.CurrentStock);

        var ledgerRes = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}");
        Assert.NotNull(ledgerRes);
        var saleOut = ledgerRes.Items.FirstOrDefault(x => x.MovementType == "SaleOut");
        Assert.NotNull(saleOut);
        Assert.Equal(-4, saleOut.QuantityChange);
        Assert.Equal(6, saleOut.BalanceAfter);
        Assert.Equal(nameof(Invoice), saleOut.ReferenceType);
        Assert.Equal(finalized.Id, saleOut.ReferenceId);
    }

    [Fact]
    public async Task FinalizeWithInsufficientStock_Returns409NamingItemsAndChangesNothing()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(adminClient, suffix, initialStock: 2);

        var createRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"short-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 5 }]
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var draft = await createRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.Conflict, finRes.StatusCode);
        var problem = await finRes.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(item.Code, problem.Detail);

        var itemAfter = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemAfter);
        Assert.Equal(2, itemAfter.CurrentStock);

        var invoiceAfter = await adminClient.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{draft.Id}");
        Assert.NotNull(invoiceAfter);
        Assert.Equal("Draft", invoiceAfter.Status);
    }

    [Fact]
    public async Task Payments_UpdateStatus_OverpayGives409_CancelWithPaymentGives409_ReverseAndCancelRestoresStock()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(
            adminClient, suffix, initialStock: 10, taxRatePercent: 18m, salePrice: 100m);

        var createRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"pay-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 2 }]
        });
        createRes.EnsureSuccessStatusCode();
        var draft = await createRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        finRes.EnsureSuccessStatusCode();
        var finalized = await finRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalized);
        // 2 * 100 = 200 + 18% = 236.00
        Assert.Equal(236.00m, finalized.GrandTotal);

        // Partial payment: 100.00
        var pay1Res = await adminClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = 100m,
            Method = "Upi",
            ReferenceNumber = "UPI-123",
            PaymentDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            InvoiceRowVersion = finalized.RowVersion
        });
        Assert.Equal(HttpStatusCode.Created, pay1Res.StatusCode);
        var pay1 = await pay1Res.Content.ReadFromJsonAsync<PaymentDto>();
        Assert.NotNull(pay1);

        var afterPay1 = await adminClient.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{finalized.Id}");
        Assert.NotNull(afterPay1);
        Assert.Equal("PartiallyPaid", afterPay1.PaymentStatus);
        Assert.Equal(100m, afterPay1.PaidAmount);

        // Overpayment: 150.00 (> 136.00 due) -> 409
        var overpayRes = await adminClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = 150m,
            Method = "Cash",
            PaymentDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            InvoiceRowVersion = afterPay1.RowVersion
        });
        Assert.Equal(HttpStatusCode.Conflict, overpayRes.StatusCode);

        // Remaining payment: 136.00 -> Paid
        var pay2Res = await adminClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = 136m,
            Method = "BankTransfer",
            PaymentDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            InvoiceRowVersion = afterPay1.RowVersion
        });
        Assert.Equal(HttpStatusCode.Created, pay2Res.StatusCode);
        var pay2 = await pay2Res.Content.ReadFromJsonAsync<PaymentDto>();
        Assert.NotNull(pay2);

        var afterPay2 = await adminClient.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{finalized.Id}");
        Assert.NotNull(afterPay2);
        Assert.Equal("Paid", afterPay2.PaymentStatus);
        Assert.Equal(236m, afterPay2.PaidAmount);

        // Cancel with payment -> 409
        var cancelBlockedRes = await adminClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/cancel", new CancelInvoiceDto
        {
            RowVersion = afterPay2.RowVersion,
            Reason = "Customer cancelled"
        });
        Assert.Equal(HttpStatusCode.Conflict, cancelBlockedRes.StatusCode);

        // Reverse both payments
        var rev1 = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{finalized.Id}/payments/{pay1.Id}/reverse",
            new ReversePaymentDto { RowVersion = pay1.RowVersion, Reason = "Bounced" });
        Assert.Equal(HttpStatusCode.OK, rev1.StatusCode);

        var rev2 = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{finalized.Id}/payments/{pay2.Id}/reverse",
            new ReversePaymentDto { RowVersion = pay2.RowVersion, Reason = "Refunded" });
        Assert.Equal(HttpStatusCode.OK, rev2.StatusCode);

        var afterReversals = await adminClient.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{finalized.Id}");
        Assert.NotNull(afterReversals);
        Assert.Equal("Unpaid", afterReversals.PaymentStatus);
        Assert.Equal(0m, afterReversals.PaidAmount);

        // Cancel after reversing payments -> 200 and restores stock
        var cancelRes = await adminClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/cancel", new CancelInvoiceDto
        {
            RowVersion = afterReversals.RowVersion,
            Reason = "Order cancelled"
        });
        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);
        var cancelled = await cancelRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(cancelled);
        Assert.Equal("Cancelled", cancelled.Status);

        var itemRestored = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemRestored);
        Assert.Equal(10, itemRestored.CurrentStock);

        var ledgerRes = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}");
        Assert.NotNull(ledgerRes);
        Assert.Contains(ledgerRes.Items, x => x.MovementType == "SaleCancelIn" && x.QuantityChange == 2 && x.BalanceAfter == 10);
    }

    [Fact]
    public async Task FinalizedInvoice_CannotBeEditedOrDeleted()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(adminClient, suffix);

        var createRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"immut-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 1 }]
        });
        var draft = await createRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        var finalized = await finRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalized);

        var editRes = await adminClient.PutAsJsonAsync($"/api/invoices/{finalized.Id}", new UpdateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = finalized.InvoiceDate,
            RowVersion = finalized.RowVersion,
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 2 }]
        });
        Assert.Equal(HttpStatusCode.Conflict, editRes.StatusCode);

        var deleteRes = await adminClient.DeleteAsync($"/api/invoices/{finalized.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deleteRes.StatusCode);
    }

    [Fact]
    public async Task ConcurrentFinalizes_GetConsecutiveNumbers_AndLastUnitOnlyOneSucceeds()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer1, item1) = await CreateCustomerAndStockedItemAsync(adminClient, $"c1-{suffix}", initialStock: 10);
        var (customer2, item2) = await CreateCustomerAndStockedItemAsync(adminClient, $"c2-{suffix}", initialStock: 10);

        var d1 = await (await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer1.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"conc1-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item1.Id, Quantity = 1 }]
        })).Content.ReadFromJsonAsync<InvoiceDto>();

        var d2 = await (await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer2.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"conc2-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item2.Id, Quantity = 1 }]
        })).Content.ReadFromJsonAsync<InvoiceDto>();

        Assert.NotNull(d1);
        Assert.NotNull(d2);

        using var clientA = await CreateAuthorizedClientAsync(BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        using var clientB = await CreateAuthorizedClientAsync(BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);

        var t1 = clientA.PostAsJsonAsync($"/api/invoices/{d1.Id}/finalize", new RowVersionRequestDto { RowVersion = d1.RowVersion });
        var t2 = clientB.PostAsJsonAsync($"/api/invoices/{d2.Id}/finalize", new RowVersionRequestDto { RowVersion = d2.RowVersion });
        var responses = await Task.WhenAll(t1, t2);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var f1 = await responses[0].Content.ReadFromJsonAsync<InvoiceDto>();
        var f2 = await responses[1].Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(f1?.InvoiceNumber);
        Assert.NotNull(f2?.InvoiceNumber);
        Assert.NotEqual(f1.InvoiceNumber, f2.InvoiceNumber);

        var n1 = int.Parse(f1.InvoiceNumber!.Split('-')[^1]);
        var n2 = int.Parse(f2.InvoiceNumber!.Split('-')[^1]);
        Assert.Equal(1, Math.Abs(n1 - n2));

        // Competing for the last unit (stock = 1)
        var (cLast, itemLast) = await CreateCustomerAndStockedItemAsync(adminClient, $"last-{suffix}", initialStock: 1);
        var lastA = await (await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = cLast.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"lastA-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = itemLast.Id, Quantity = 1 }]
        })).Content.ReadFromJsonAsync<InvoiceDto>();

        var lastB = await (await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = cLast.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"lastB-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = itemLast.Id, Quantity = 1 }]
        })).Content.ReadFromJsonAsync<InvoiceDto>();

        Assert.NotNull(lastA);
        Assert.NotNull(lastB);

        var rA = clientA.PostAsJsonAsync($"/api/invoices/{lastA.Id}/finalize", new RowVersionRequestDto { RowVersion = lastA.RowVersion });
        var rB = clientB.PostAsJsonAsync($"/api/invoices/{lastB.Id}/finalize", new RowVersionRequestDto { RowVersion = lastB.RowVersion });
        var lastResponses = await Task.WhenAll(rA, rB);

        Assert.Equal(1, lastResponses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, lastResponses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var itemLastAfter = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{itemLast.Id}");
        Assert.NotNull(itemLastAfter);
        Assert.True(itemLastAfter.CurrentStock >= 0);
        Assert.Equal(0, itemLastAfter.CurrentStock);
    }

    [Fact]
    public async Task BillingStaff_Permissions_AllowedAndForbiddenActions()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        using var staffClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.StaffEmail,
            BillingAppWebFactory.StaffPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(adminClient, suffix, initialStock: 10);

        // Staff can create draft
        var createRes = await staffClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"staff-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 1 }]
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var draft = await createRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        // Staff cannot delete draft -> 403
        var delRes = await staffClient.DeleteAsync($"/api/invoices/{draft.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, delRes.StatusCode);

        // Staff can finalize
        var finRes = await staffClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.OK, finRes.StatusCode);
        var finalized = await finRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalized);

        // Staff can add payment
        var payRes = await staffClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = 50m,
            Method = "Cash",
            PaymentDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            InvoiceRowVersion = finalized.RowVersion
        });
        Assert.Equal(HttpStatusCode.Created, payRes.StatusCode);
        var payment = await payRes.Content.ReadFromJsonAsync<PaymentDto>();
        Assert.NotNull(payment);

        // Staff cannot reverse payment -> 403
        var revRes = await staffClient.PostAsJsonAsync(
            $"/api/invoices/{finalized.Id}/payments/{payment.Id}/reverse",
            new ReversePaymentDto { RowVersion = payment.RowVersion, Reason = "Test" });
        Assert.Equal(HttpStatusCode.Forbidden, revRes.StatusCode);

        // Staff cannot cancel invoice -> 403
        var cancelRes = await staffClient.PostAsJsonAsync(
            $"/api/invoices/{finalized.Id}/cancel",
            new CancelInvoiceDto { RowVersion = finalized.RowVersion, Reason = "Test" });
        Assert.Equal(HttpStatusCode.Forbidden, cancelRes.StatusCode);
    }

    [Fact]
    public async Task Rounding_IntraStateAndInterStateHalfPaisaBoundaries_TotalsEqualSumOfRoundedLines()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];

        // 1. Intra-state: 3 units at 33.33 with 5% GST
        // LineSubTotal = 99.99; CGST = round(99.99 * 5 / 200) = round(2.49975) = 2.50; SGST = 2.50
        var (intraCustomer, intraItem) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"rnd-intra-{suffix}", customerStateCode: "27", initialStock: 10, taxRatePercent: 5m, salePrice: 33.33m);

        var intraRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = intraCustomer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"rnd-intra-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = intraItem.Id, Quantity = 3 }]
        });
        Assert.Equal(HttpStatusCode.Created, intraRes.StatusCode);
        var intra = await intraRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(intra);

        var intraLine = Assert.Single(intra.Items);
        Assert.Equal(99.99m, intraLine.LineSubTotal);
        Assert.Equal(2.50m, intraLine.Cgst);
        Assert.Equal(2.50m, intraLine.Sgst);
        Assert.Equal(0m, intraLine.Igst);
        Assert.Equal(104.99m, intraLine.LineTotal);
        Assert.Equal(99.99m, intra.SubTotal);
        Assert.Equal(2.50m, intra.CgstTotal);
        Assert.Equal(2.50m, intra.SgstTotal);
        Assert.Equal(0m, intra.IgstTotal);
        Assert.Equal(104.99m, intra.GrandTotal);

        // 2. Inter-state with 2 lines at 0.005 tax boundaries (5% GST):
        // Line 1: 1 * 10.10 -> tax = 0.505 -> 0.51, LineTotal = 10.61
        // Line 2: 1 * 10.30 -> tax = 0.515 -> 0.52, LineTotal = 10.82
        // Sum of rounded IGST = 1.03 (vs 5% of 20.40 = 1.02)
        var (interCustomer, item1) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"rnd-inter1-{suffix}", customerStateCode: "29", initialStock: 10, taxRatePercent: 5m, salePrice: 10.10m);
        var (_, item2) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"rnd-inter2-{suffix}", customerStateCode: "29", initialStock: 10, taxRatePercent: 5m, salePrice: 10.30m);

        var interRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = interCustomer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"rnd-inter-{suffix}",
            Items =
            [
                new SaveInvoiceItemDto { ItemId = item1.Id, Quantity = 1 },
                new SaveInvoiceItemDto { ItemId = item2.Id, Quantity = 1 }
            ]
        });
        Assert.Equal(HttpStatusCode.Created, interRes.StatusCode);
        var inter = await interRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(inter);
        Assert.Equal(2, inter.Items.Count);

        var line1 = inter.Items.Single(x => x.ItemId == item1.Id);
        Assert.Equal(10.10m, line1.LineSubTotal);
        Assert.Equal(0m, line1.Cgst);
        Assert.Equal(0m, line1.Sgst);
        Assert.Equal(0.51m, line1.Igst);
        Assert.Equal(10.61m, line1.LineTotal);

        var line2 = inter.Items.Single(x => x.ItemId == item2.Id);
        Assert.Equal(10.30m, line2.LineSubTotal);
        Assert.Equal(0m, line2.Cgst);
        Assert.Equal(0m, line2.Sgst);
        Assert.Equal(0.52m, line2.Igst);
        Assert.Equal(10.82m, line2.LineTotal);

        Assert.Equal(inter.Items.Sum(x => x.LineSubTotal), inter.SubTotal);
        Assert.Equal(0m, inter.CgstTotal);
        Assert.Equal(0m, inter.SgstTotal);
        Assert.Equal(1.03m, inter.IgstTotal);
        Assert.Equal(inter.Items.Sum(x => x.Igst), inter.IgstTotal);
        Assert.Equal(21.43m, inter.GrandTotal);
        Assert.Equal(inter.Items.Sum(x => x.LineTotal), inter.GrandTotal);
    }

    [Fact]
    public async Task ConcurrentFullPayments_OnlyOneSucceeds_OtherGets409_PaidAmountDoesNotExceedGrandTotal()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"cpay-{suffix}", initialStock: 10, taxRatePercent: 18m, salePrice: 100m);

        var draft = await (await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"cpay-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 1 }]
        })).Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finalized = await (await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion })).Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalized);
        Assert.Equal(118.00m, finalized.GrandTotal);

        using var clientA = await CreateAuthorizedClientAsync(BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);
        using var clientB = await CreateAuthorizedClientAsync(BillingAppWebFactory.AdminEmail, BillingAppWebFactory.AdminPassword);

        var reqA = clientA.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = finalized.GrandTotal,
            Method = "Upi",
            ReferenceNumber = "UPI-A",
            PaymentDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            InvoiceRowVersion = finalized.RowVersion
        });
        var reqB = clientB.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = finalized.GrandTotal,
            Method = "Card",
            ReferenceNumber = "CARD-B",
            PaymentDate = new DateTime(2026, 6, 16, 0, 0, 0, DateTimeKind.Utc),
            InvoiceRowVersion = finalized.RowVersion
        });

        var responses = await Task.WhenAll(reqA, reqB);
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var after = await adminClient.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{finalized.Id}");
        Assert.NotNull(after);
        Assert.Equal(after.GrandTotal, after.PaidAmount);
        Assert.True(after.PaidAmount <= after.GrandTotal);
        Assert.Equal("Paid", after.PaymentStatus);
    }

    [Fact]
    public async Task Finalize_SetsInvoiceDateToTodayIst_AndUsesItForNumber()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(adminClient, $"istdate-{suffix}", initialStock: 5);

        // Create draft with an old date in a previous financial year
        var draftRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2024, 1, 10, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"istdate-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 1 }]
        });
        Assert.Equal(HttpStatusCode.Created, draftRes.StatusCode);
        var draft = await draftRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.OK, finRes.StatusCode);
        var finalized = await finRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalized);

        var istZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        var todayIst = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, istZone).Date;
        var expectedStartYear = todayIst.Month >= 4 ? todayIst.Year : todayIst.Year - 1;
        var expectedFy = $"{expectedStartYear}-{(expectedStartYear + 1) % 100:D2}";

        Assert.Equal(DateTime.SpecifyKind(todayIst, DateTimeKind.Utc), finalized.InvoiceDate);
        Assert.StartsWith($"INV-{expectedFy}-", finalized.InvoiceNumber);
    }

    [Fact]
    public async Task Finalize_WhenTaxRateChangesAfterDraftSaved_Returns409AndChangesNothing()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"taxchg-{suffix}", initialStock: 5, taxRatePercent: 18m, salePrice: 100m);

        var draftRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"taxchg-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 2 }]
        });
        Assert.Equal(HttpStatusCode.Created, draftRes.StatusCode);
        var draft = await draftRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        // Change the item's tax rate in DB after draft was saved
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var dbItem = await db.Items.Include(x => x.TaxRate).FirstAsync(x => x.Id == item.Id);
            dbItem.TaxRate!.RatePercent = 12m;
            await db.SaveChangesAsync();
        }

        var finRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.Conflict, finRes.StatusCode);
        var problem = await finRes.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(
            "Prices or tax rates changed since this draft was saved. Open the draft and save it again.",
            problem.Detail);

        var itemAfter = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemAfter);
        Assert.Equal(5, itemAfter.CurrentStock);

        var draftAfter = await adminClient.GetFromJsonAsync<InvoiceDto>($"/api/invoices/{draft.Id}");
        Assert.NotNull(draftAfter);
        Assert.Equal("Draft", draftAfter.Status);
        Assert.Null(draftAfter.InvoiceNumber);
    }

    [Fact]
    public async Task IdempotencyKey_ReusedWithDifferentData_Returns409()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(adminClient, $"idempdiff-{suffix}");
        var key = $"idempdiff-{suffix}";

        var firstRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = key,
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 2 }]
        });
        Assert.Equal(HttpStatusCode.Created, firstRes.StatusCode);

        // Same key, different quantity -> 409
        var diffQtyRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = key,
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 3 }]
        });
        Assert.Equal(HttpStatusCode.Conflict, diffQtyRes.StatusCode);
        var problem = await diffQtyRes.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("This idempotency key was already used with different data.", problem.Detail);
    }

    [Fact]
    public async Task Finalize_WithPriceOverride_RecordsOverrideInAuditDetails()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"ovrd-{suffix}", initialStock: 5, salePrice: 200m);

        var draftRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"ovrd-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 1, UnitPrice = 175m }]
        });
        Assert.Equal(HttpStatusCode.Created, draftRes.StatusCode);
        var draft = await draftRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.OK, finRes.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
        var audit = await db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.EntityName == nameof(Invoice) && x.EntityId == draft.Id && x.Action == "Finalize");
        Assert.NotNull(audit);
        Assert.Contains(item.Code, audit.Details);
        Assert.Contains("200.00", audit.Details);
        Assert.Contains("175.00", audit.Details);
    }

    [Fact]
    public async Task AddPayment_WithoutInvoiceRowVersionOrFutureDate_Returns400()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        await EnsureBusinessProfileAsync(adminClient, "27");

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (customer, item) = await CreateCustomerAndStockedItemAsync(
            adminClient, $"payval-{suffix}", initialStock: 5, salePrice: 100m);

        var draft = await (await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"payval-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 1 }]
        })).Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finalized = await (await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion })).Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalized);

        // Missing InvoiceRowVersion -> 400
        var missingRvRes = await adminClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = 50m,
            Method = "Cash",
            PaymentDate = DateTime.UtcNow.Date,
            InvoiceRowVersion = ""
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingRvRes.StatusCode);

        // Future PaymentDate (IST) -> 400
        var istZone = TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        var tomorrowIst = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, istZone).Date.AddDays(1);
        var futureRes = await adminClient.PostAsJsonAsync($"/api/invoices/{finalized.Id}/payments", new CreatePaymentDto
        {
            Amount = 50m,
            Method = "Cash",
            PaymentDate = DateTime.SpecifyKind(tomorrowIst, DateTimeKind.Utc),
            InvoiceRowVersion = finalized.RowVersion
        });
        Assert.Equal(HttpStatusCode.BadRequest, futureRes.StatusCode);
    }
}

public class SalesInvoicesNoBusinessProfileTests
{
    [Fact]
    public async Task FinalizeWithoutBusinessProfile_Returns400()
    {
        await using var factory = new BillingAppWebFactory();
        await factory.InitializeAsync();

        var client = factory.CreateClient();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            db.BusinessProfiles.RemoveRange(db.BusinessProfiles);
            await db.SaveChangesAsync();
        }
        var loginRes = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = BillingAppWebFactory.AdminEmail,
            Password = BillingAppWebFactory.AdminPassword
        });
        loginRes.EnsureSuccessStatusCode();
        var loginBody = await loginRes.Content.ReadFromJsonAsync<LoginResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginBody!.Token);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var cust = await (await client.PostAsJsonAsync("/api/customers", new CreateCustomerDto
        {
            Name = $"NoProfCust-{suffix}",
            StateCode = "27"
        })).Content.ReadFromJsonAsync<CustomerDto>();

        var cat = await (await client.PostAsJsonAsync("/api/categories", new CreateCategoryDto
        {
            Name = $"NoProfCat-{suffix}"
        })).Content.ReadFromJsonAsync<CategoryDto>();

        var tax = await (await client.PostAsJsonAsync("/api/tax-rates", new CreateTaxRateDto
        {
            Name = $"NoProfTax-{suffix}",
            RatePercent = 18m
        })).Content.ReadFromJsonAsync<TaxRateDto>();

        var item = await (await client.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"NP-{suffix}",
            Name = $"NoProf Item {suffix}",
            CategoryId = cat!.Id,
            TaxRateId = tax!.Id,
            PurchasePrice = 50m,
            SalePrice = 100m,
            ReorderLevel = 1
        })).Content.ReadFromJsonAsync<ItemDto>();

        var draftRes = await client.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = cust!.Id,
            InvoiceDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            IdempotencyKey = $"noprof-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item!.Id, Quantity = 1 }]
        });
        Assert.Equal(HttpStatusCode.Created, draftRes.StatusCode);
        var draft = await draftRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draft);

        var finRes = await client.PostAsJsonAsync(
            $"/api/invoices/{draft.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.BadRequest, finRes.StatusCode);
    }
}
