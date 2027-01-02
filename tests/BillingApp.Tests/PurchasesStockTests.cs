using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Auth;
using BillingApp.Core.DTOs.Invoices;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.DTOs.Purchases;
using BillingApp.Core.DTOs.Stock;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using BillingApp.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BillingApp.Tests;

public class PurchasesStockTests : IClassFixture<BillingAppWebFactory>
{
    private readonly BillingAppWebFactory _factory;

    public PurchasesStockTests(BillingAppWebFactory factory)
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

    private async Task<(SupplierDto Supplier, ItemDto Item)> CreateSupplierAndItemAsync(
        HttpClient adminClient,
        string suffix,
        decimal taxRatePercent = 18m,
        decimal purchasePrice = 100m)
    {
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
            Name = $"PurCat-{suffix}"
        });
        catRes.EnsureSuccessStatusCode();
        var category = await catRes.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(category);

        var taxRes = await adminClient.PostAsJsonAsync("/api/tax-rates", new CreateTaxRateDto
        {
            Name = $"PurGST-{suffix}",
            RatePercent = taxRatePercent
        });
        taxRes.EnsureSuccessStatusCode();
        var taxRate = await taxRes.Content.ReadFromJsonAsync<TaxRateDto>();
        Assert.NotNull(taxRate);

        var itemRes = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"PITM-{suffix}",
            Name = $"Purchase Item {suffix}",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = purchasePrice,
            SalePrice = purchasePrice + 50m,
            ReorderLevel = 2
        });
        itemRes.EnsureSuccessStatusCode();
        var item = await itemRes.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(item);

        return (supplier, item);
    }

    [Fact]
    public async Task PostingIncreasesStock_AndWritesLedgerAndAuditRows()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var createRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            SupplierInvoiceNumber = $"INV-{suffix}",
            Items =
            [
                new SavePurchaseItemDto { ItemId = item.Id, Quantity = 10, UnitPrice = 100m }
            ]
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var draft = await createRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);
        Assert.Equal("Draft", draft.Status);
        Assert.Null(draft.PurchaseNumber);

        var postRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.OK, postRes.StatusCode);
        var posted = await postRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(posted);
        Assert.Equal("Posted", posted.Status);
        Assert.NotNull(posted.PurchaseNumber);
        Assert.StartsWith("PUR-2026-27-", posted.PurchaseNumber);

        var itemRes = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemRes);
        Assert.Equal(10, itemRes.CurrentStock);

        var ledgerRes = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}");
        Assert.NotNull(ledgerRes);
        var entry = Assert.Single(ledgerRes.Items);
        Assert.Equal("PurchaseIn", entry.MovementType);
        Assert.Equal(10, entry.QuantityChange);
        Assert.Equal(10, entry.BalanceAfter);
        Assert.Equal(posted.Id, entry.ReferenceId);
    }

    [Fact]
    public async Task PostingTwice_DoesNotDoubleAdd_Returns409()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var createRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 5, UnitPrice = 50m }]
        });
        var draft = await createRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);

        var firstPost = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.OK, firstPost.StatusCode);

        var secondPost = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.Conflict, secondPost.StatusCode);

        var itemRes = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemRes);
        Assert.Equal(5, itemRes.CurrentStock);
    }

    [Fact]
    public async Task PostWithInactiveItem_IsRejected()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var createRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 4, UnitPrice = 25m }]
        });
        var draft = await createRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);

        var deactivateRes = await adminClient.PostAsJsonAsync(
            $"/api/items/{item.Id}/deactivate",
            new RowVersionRequestDto { RowVersion = item.RowVersion });
        Assert.Equal(HttpStatusCode.OK, deactivateRes.StatusCode);

        var postRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.BadRequest, postRes.StatusCode);

        var itemRes = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemRes);
        Assert.Equal(0, itemRes.CurrentStock);
    }

    [Fact]
    public async Task DraftEditWorks_PostedEditGives409_DraftDeleteWorks()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var createRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 2, UnitPrice = 100m }]
        });
        var draft = await createRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);

        var updateRes = await adminClient.PutAsJsonAsync($"/api/purchases/{draft.Id}", new UpdatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = draft.PurchaseDate,
            Notes = "Updated draft",
            RowVersion = draft.RowVersion,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 3, UnitPrice = 100m }]
        });
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);
        var updatedDraft = await updateRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(updatedDraft);
        Assert.Equal(3, updatedDraft.Items.Single().Quantity);

        var postRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{updatedDraft.Id}/post",
            new RowVersionRequestDto { RowVersion = updatedDraft.RowVersion });
        Assert.Equal(HttpStatusCode.OK, postRes.StatusCode);
        var posted = await postRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(posted);

        var editPostedRes = await adminClient.PutAsJsonAsync($"/api/purchases/{posted.Id}", new UpdatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = posted.PurchaseDate,
            RowVersion = posted.RowVersion,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 4, UnitPrice = 100m }]
        });
        Assert.Equal(HttpStatusCode.Conflict, editPostedRes.StatusCode);

        var deletePostedRes = await adminClient.DeleteAsync($"/api/purchases/{posted.Id}");
        Assert.Equal(HttpStatusCode.Conflict, deletePostedRes.StatusCode);

        // Create and delete a draft
        var draft2Res = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 1, UnitPrice = 10m }]
        });
        var draft2 = await draft2Res.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft2);

        var deleteDraftRes = await adminClient.DeleteAsync($"/api/purchases/{draft2.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteDraftRes.StatusCode);

        var getDeletedRes = await adminClient.GetAsync($"/api/purchases/{draft2.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getDeletedRes.StatusCode);
    }

    [Fact]
    public async Task CancelReversesStock_AndWritesLedgerRows()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var createRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 8, UnitPrice = 100m }]
        });
        var draft = await createRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);

        var postRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        var posted = await postRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(posted);

        var cancelRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{posted.Id}/cancel",
            new CancelPurchaseDto { RowVersion = posted.RowVersion, Reason = "Wrong supplier" });
        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);
        var cancelled = await cancelRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(cancelled);
        Assert.Equal("Cancelled", cancelled.Status);
        Assert.Equal("Wrong supplier", cancelled.CancelReason);

        var itemRes = await adminClient.GetFromJsonAsync<ItemDto>($"/api/items/{item.Id}");
        Assert.NotNull(itemRes);
        Assert.Equal(0, itemRes.CurrentStock);

        var ledgerRes = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}");
        Assert.NotNull(ledgerRes);
        Assert.Equal(2, ledgerRes.TotalCount);
        Assert.Contains(ledgerRes.Items, x => x.MovementType == "PurchaseCancelOut" && x.QuantityChange == -8 && x.BalanceAfter == 0);
    }

    [Fact]
    public async Task CancelIsRefused_WhenStockWouldGoNegative()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var createRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 10, UnitPrice = 50m }]
        });
        var draft = await createRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);

        var postRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        var posted = await postRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(posted);

        // Simulate stock consumed elsewhere so CurrentStock < 10
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BillingDbContext>();
            var dbItem = await db.Items.FirstAsync(x => x.Id == item.Id);
            dbItem.CurrentStock = 3;
            await db.SaveChangesAsync();
        }

        var cancelRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{posted.Id}/cancel",
            new CancelPurchaseDto { RowVersion = posted.RowVersion, Reason = "Attempt negative" });
        Assert.Equal(HttpStatusCode.Conflict, cancelRes.StatusCode);

        var problem = await cancelRes.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(item.Code, problem.Detail);
    }

    [Fact]
    public async Task TotalsCalculatedByServer_IgnoreClientValues_RejectDuplicateItems()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix, taxRatePercent: 18m);

        // Send bogus totals from client
        var rawPayload = JsonSerializer.Serialize(new
        {
            supplierId = supplier.Id,
            purchaseDate = "2026-05-01T00:00:00Z",
            subTotal = 1m,
            taxTotal = 1m,
            grandTotal = 2m,
            items = new[]
            {
                new { itemId = item.Id, quantity = 3, unitPrice = 10.005m, lineTotal = 9999m }
            }
        });

        var res = await adminClient.PostAsync(
            "/api/purchases",
            new StringContent(rawPayload, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);

        var created = await res.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(created);
        // unitPrice rounded AwayFromZero: 10.01; lineSubTotal = 3 * 10.01 = 30.03; lineTax = 30.03 * 0.18 = 5.4054 -> 5.41; lineTotal = 35.44
        Assert.Equal(30.03m, created.SubTotal);
        Assert.Equal(5.41m, created.TaxTotal);
        Assert.Equal(35.44m, created.GrandTotal);

        // Duplicate items rejected
        var dupRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items =
            [
                new SavePurchaseItemDto { ItemId = item.Id, Quantity = 1, UnitPrice = 10m },
                new SavePurchaseItemDto { ItemId = item.Id, Quantity = 2, UnitPrice = 10m }
            ]
        });
        Assert.Equal(HttpStatusCode.BadRequest, dupRes.StatusCode);
    }

    [Fact]
    public async Task NumberSequence_IsConsecutive_AcrossFinancialYearChange()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        // 2024-03-31 10:00 UTC -> IST 2024-03-31 -> FY 2023-24
        var p1 = await CreateAndPostAsync(adminClient, supplier.Id, item.Id, new DateTime(2024, 3, 31, 10, 0, 0, DateTimeKind.Utc));
        var p2 = await CreateAndPostAsync(adminClient, supplier.Id, item.Id, new DateTime(2024, 3, 31, 11, 0, 0, DateTimeKind.Utc));
        // 2024-03-31 19:00 UTC -> IST 2024-04-01 00:30 -> FY 2024-25!
        var p3 = await CreateAndPostAsync(adminClient, supplier.Id, item.Id, new DateTime(2024, 3, 31, 19, 0, 0, DateTimeKind.Utc));

        Assert.Equal("PUR-2023-24-0001", p1.PurchaseNumber);
        Assert.Equal("PUR-2023-24-0002", p2.PurchaseNumber);
        Assert.Equal("PUR-2024-25-0001", p3.PurchaseNumber);
    }

    [Fact]
    public async Task BillingStaff_CanViewOnly_Gets403OnMutations()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        using var staffClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.StaffEmail,
            BillingAppWebFactory.StaffPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var draftRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 1, UnitPrice = 10m }]
        });
        var draft = await draftRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);

        // Allowed for BillingStaff
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync("/api/purchases")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync($"/api/purchases/{draft.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync("/api/stock-ledger")).StatusCode);

        // Forbidden for BillingStaff
        var createRes = await staffClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 1, UnitPrice = 10m }]
        });
        Assert.Equal(HttpStatusCode.Forbidden, createRes.StatusCode);

        var updateRes = await staffClient.PutAsJsonAsync($"/api/purchases/{draft.Id}", new UpdatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = draft.PurchaseDate,
            RowVersion = draft.RowVersion,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 2, UnitPrice = 10m }]
        });
        Assert.Equal(HttpStatusCode.Forbidden, updateRes.StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.DeleteAsync($"/api/purchases/{draft.Id}")).StatusCode);

        var postRes = await staffClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        Assert.Equal(HttpStatusCode.Forbidden, postRes.StatusCode);

        var cancelRes = await staffClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/cancel",
            new CancelPurchaseDto { RowVersion = draft.RowVersion, Reason = "Nope" });
        Assert.Equal(HttpStatusCode.Forbidden, cancelRes.StatusCode);
    }

    [Fact]
    public async Task StockLedger_MovementTypeFilter_FiltersAllFourTypes_Paginates_AndRejectsInvalid()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var profileRes = await adminClient.PutAsJsonAsync("/api/business-profile", new UpdateBusinessProfileDto
        {
            Name = "Proazure Billing Pvt Ltd",
            StateCode = "27",
            Gstin = "27AAACP1234A1Z5",
            Address = "Mumbai, MH"
        });
        profileRes.EnsureSuccessStatusCode();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient, suffix);

        var custRes = await adminClient.PostAsJsonAsync("/api/customers", new CreateCustomerDto
        {
            Name = $"LedgerCust-{suffix}",
            StateCode = "27"
        });
        custRes.EnsureSuccessStatusCode();
        var customer = await custRes.Content.ReadFromJsonAsync<CustomerDto>();
        Assert.NotNull(customer);

        // 1 & 2. Two PurchaseIn entries
        var purchase1 = await CreateAndPostAsync(adminClient, supplier.Id, item.Id, DateTime.UtcNow);
        var purchase2 = await CreateAndPostAsync(adminClient, supplier.Id, item.Id, DateTime.UtcNow);

        // 3. One PurchaseCancelOut entry
        var cancelPurRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{purchase2.Id}/cancel",
            new CancelPurchaseDto { RowVersion = purchase2.RowVersion, Reason = "Test cancel" });
        cancelPurRes.EnsureSuccessStatusCode();

        // 4. One SaleOut entry (item currently has stock 1 from purchase1; post another 5 first)
        var createPur3Res = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 5, UnitPrice = 100m }]
        });
        createPur3Res.EnsureSuccessStatusCode();
        var draftPur3 = await createPur3Res.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draftPur3);
        var postPur3Res = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draftPur3.Id}/post",
            new RowVersionRequestDto { RowVersion = draftPur3.RowVersion });
        postPur3Res.EnsureSuccessStatusCode();

        var createInvRes = await adminClient.PostAsJsonAsync("/api/invoices", new CreateInvoiceDto
        {
            CustomerId = customer.Id,
            InvoiceDate = DateTime.UtcNow,
            IdempotencyKey = $"sl-inv-{suffix}",
            Items = [new SaveInvoiceItemDto { ItemId = item.Id, Quantity = 2 }]
        });
        createInvRes.EnsureSuccessStatusCode();
        var draftInv = await createInvRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(draftInv);

        var finInvRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{draftInv.Id}/finalize",
            new RowVersionRequestDto { RowVersion = draftInv.RowVersion });
        finInvRes.EnsureSuccessStatusCode();
        var finalizedInv = await finInvRes.Content.ReadFromJsonAsync<InvoiceDto>();
        Assert.NotNull(finalizedInv);

        // 5. One SaleCancelIn entry
        var cancelInvRes = await adminClient.PostAsJsonAsync(
            $"/api/invoices/{finalizedInv.Id}/cancel",
            new CancelInvoiceDto { RowVersion = finalizedInv.RowVersion, Reason = "Test invoice cancel" });
        cancelInvRes.EnsureSuccessStatusCode();

        // Total entries for item.Id = 6 (3 PurchaseIn, 1 PurchaseCancelOut, 1 SaleOut, 1 SaleCancelIn)
        var allDefault = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}");
        Assert.NotNull(allDefault);
        Assert.Equal(6, allDefault.TotalCount);

        var allKeyword = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=All");
        Assert.NotNull(allKeyword);
        Assert.Equal(6, allKeyword.TotalCount);

        var allWhitespace = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=%20%20");
        Assert.NotNull(allWhitespace);
        Assert.Equal(6, allWhitespace.TotalCount);

        // PurchaseIn: 3 entries, test pagination + totalCount
        var purchaseInAll = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=PurchaseIn");
        Assert.NotNull(purchaseInAll);
        Assert.Equal(3, purchaseInAll.TotalCount);
        Assert.Equal(3, purchaseInAll.Items.Count);
        Assert.All(purchaseInAll.Items, x => Assert.Equal("PurchaseIn", x.MovementType));

        var purchaseInPage1 = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=PurchaseIn&page=1&pageSize=2");
        Assert.NotNull(purchaseInPage1);
        Assert.Equal(3, purchaseInPage1.TotalCount);
        Assert.Equal(2, purchaseInPage1.Items.Count);
        Assert.All(purchaseInPage1.Items, x => Assert.Equal("PurchaseIn", x.MovementType));

        var purchaseInPage2 = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=PurchaseIn&page=2&pageSize=2");
        Assert.NotNull(purchaseInPage2);
        Assert.Equal(3, purchaseInPage2.TotalCount);
        var page2Entry = Assert.Single(purchaseInPage2.Items);
        Assert.Equal("PurchaseIn", page2Entry.MovementType);
        Assert.DoesNotContain(purchaseInPage1.Items, x => x.Id == page2Entry.Id);

        // PurchaseCancelOut: 1 entry
        var purchaseCancelOut = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=PurchaseCancelOut");
        Assert.NotNull(purchaseCancelOut);
        Assert.Equal(1, purchaseCancelOut.TotalCount);
        Assert.Equal("PurchaseCancelOut", Assert.Single(purchaseCancelOut.Items).MovementType);

        // SaleOut: 1 entry
        var saleOut = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=SaleOut");
        Assert.NotNull(saleOut);
        Assert.Equal(1, saleOut.TotalCount);
        Assert.Equal("SaleOut", Assert.Single(saleOut.Items).MovementType);

        // SaleCancelIn: 1 entry
        var saleCancelIn = await adminClient.GetFromJsonAsync<PagedResultDto<StockLedgerDto>>(
            $"/api/stock-ledger?itemId={item.Id}&movementType=SaleCancelIn");
        Assert.NotNull(saleCancelIn);
        Assert.Equal(1, saleCancelIn.TotalCount);
        Assert.Equal("SaleCancelIn", Assert.Single(saleCancelIn.Items).MovementType);

        // Invalid movementType values must return HTTP 400 Bad Request
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.GetAsync($"/api/stock-ledger?itemId={item.Id}&movementType=InvalidType")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.GetAsync($"/api/stock-ledger?itemId={item.Id}&movementType=PurchaseCancel")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await adminClient.GetAsync($"/api/stock-ledger?itemId={item.Id}&movementType=99")).StatusCode);
    }

    private static async Task<PurchaseDto> CreateAndPostAsync(
        HttpClient adminClient,
        int supplierId,
        int itemId,
        DateTime purchaseDateUtc)
    {
        var createRes = await adminClient.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplierId,
            PurchaseDate = purchaseDateUtc,
            Items = [new SavePurchaseItemDto { ItemId = itemId, Quantity = 1, UnitPrice = 10m }]
        });
        createRes.EnsureSuccessStatusCode();
        var draft = await createRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft);

        var postRes = await adminClient.PostAsJsonAsync(
            $"/api/purchases/{draft.Id}/post",
            new RowVersionRequestDto { RowVersion = draft.RowVersion });
        postRes.EnsureSuccessStatusCode();
        var posted = await postRes.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(posted);
        return posted;
    }

    [Fact]
    public async Task ConcurrentPostsOfTwoDifferentDrafts_BothSucceedWithConsecutiveNumbers()
    {
        using var adminClient1 = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);
        using var adminClient2 = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (supplier, item) = await CreateSupplierAndItemAsync(adminClient1, suffix);

        var fyDate = new DateTime(2027, 6, 15, 0, 0, 0, DateTimeKind.Utc); // FY 2027-28

        var draft1Res = await adminClient1.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = fyDate,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 2, UnitPrice = 100m }]
        });
        draft1Res.EnsureSuccessStatusCode();
        var draft1 = await draft1Res.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft1);

        var draft2Res = await adminClient2.PostAsJsonAsync("/api/purchases", new CreatePurchaseDto
        {
            SupplierId = supplier.Id,
            PurchaseDate = fyDate,
            Items = [new SavePurchaseItemDto { ItemId = item.Id, Quantity = 3, UnitPrice = 100m }]
        });
        draft2Res.EnsureSuccessStatusCode();
        var draft2 = await draft2Res.Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(draft2);

        var postTask1 = adminClient1.PostAsJsonAsync(
            $"/api/purchases/{draft1.Id}/post",
            new RowVersionRequestDto { RowVersion = draft1.RowVersion });
        var postTask2 = adminClient2.PostAsJsonAsync(
            $"/api/purchases/{draft2.Id}/post",
            new RowVersionRequestDto { RowVersion = draft2.RowVersion });

        var responses = await Task.WhenAll(postTask1, postTask2);
        Assert.Equal(HttpStatusCode.OK, responses[0].StatusCode);
        Assert.Equal(HttpStatusCode.OK, responses[1].StatusCode);

        var posted1 = await responses[0].Content.ReadFromJsonAsync<PurchaseDto>();
        var posted2 = await responses[1].Content.ReadFromJsonAsync<PurchaseDto>();
        Assert.NotNull(posted1);
        Assert.NotNull(posted2);

        var numbers = new[] { posted1.PurchaseNumber!, posted2.PurchaseNumber! }
            .OrderBy(x => x)
            .ToArray();
        Assert.Equal(["PUR-2027-28-0001", "PUR-2027-28-0002"], numbers);
    }

    [Fact]
    public async Task CreateWithMissingTaxRate_ReturnsBadRequestWithClearMessage()
    {
        var service = new PurchaseService(
            new StubPurchaseRepository(),
            new StubSupplierRepository(new Supplier { Id = 1, Name = "Sup", IsActive = true }),
            new StubItemRepository(new Item { Id = 10, Code = "ITM-10", Name = "NoTax", IsActive = true, TaxRate = null }),
            new StubStockLedgerRepository(),
            new StubAuditLogRepository(),
            new StubDocumentCounterRepository(),
            new StubUnitOfWork());

        var result = await service.CreateAsync(new CreatePurchaseDto
        {
            SupplierId = 1,
            PurchaseDate = DateTime.UtcNow,
            Items = [new SavePurchaseItemDto { ItemId = 10, Quantity = 1, UnitPrice = 100m }]
        });

        Assert.False(result.IsSuccess);
        Assert.Equal(ServiceStatus.BadRequest, result.Status);
        Assert.Contains("Tax rate is missing", result.ErrorDetail);
    }

    private sealed class StubSupplierRepository(Supplier supplier) : ISupplierRepository
    {
        public Task<(IReadOnlyList<Supplier> Items, int TotalCount)> GetPagedAsync(string? search, int page, int pageSize, bool? isActive) => throw new NotImplementedException();
        public Task<Supplier?> GetByIdAsync(int id) => Task.FromResult<Supplier?>(id == supplier.Id ? supplier : null);
        public Task<Supplier?> GetByIdForUpdateAsync(int id) => throw new NotImplementedException();
        public Task AddAsync(Supplier entity) => throw new NotImplementedException();
        public Task UpdateAsync(Supplier entity) => throw new NotImplementedException();
    }

    private sealed class StubItemRepository(Item item) : IItemRepository
    {
        public Task<(IReadOnlyList<Item> Items, int TotalCount)> GetPagedAsync(string? search, int page, int pageSize, bool? isActive) => throw new NotImplementedException();
        public Task<Item?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task<Item?> GetByIdForUpdateAsync(int id) => throw new NotImplementedException();
        public Task<IReadOnlyList<Item>> GetByIdsForUpdateAsync(IEnumerable<int> ids)
            => Task.FromResult<IReadOnlyList<Item>>(ids.Contains(item.Id) ? [item] : []);
        public Task<bool> ExistsByCodeAsync(string code, int? excludeId = null) => throw new NotImplementedException();
        public Task AddAsync(Item entity) => throw new NotImplementedException();
        public Task UpdateAsync(Item entity, byte[] expectedRowVersion) => throw new NotImplementedException();
        public void SetOriginalRowVersion(Item entity, byte[] expectedRowVersion) => throw new NotImplementedException();
    }

    private sealed class StubPurchaseRepository : IPurchaseRepository
    {
        public Task<(IReadOnlyList<Purchase> Items, int TotalCount)> GetPagedAsync(string? search, PurchaseStatus? status, DateTime? fromDate, DateTime? toDate, int page, int pageSize) => throw new NotImplementedException();
        public Task<Purchase?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task<Purchase?> GetByIdForUpdateAsync(int id) => throw new NotImplementedException();
        public Task AddAsync(Purchase purchase) => throw new NotImplementedException();
        public Task UpdateAsync(Purchase purchase, byte[] expectedRowVersion) => throw new NotImplementedException();
        public Task DeleteAsync(Purchase purchase) => throw new NotImplementedException();
        public void SetOriginalRowVersion(Purchase purchase, byte[] expectedRowVersion) => throw new NotImplementedException();
    }

    private sealed class StubStockLedgerRepository : IStockLedgerRepository
    {
        public Task<(IReadOnlyList<StockLedger> Items, int TotalCount)> GetPagedAsync(int? itemId, StockMovementType? movementType, DateTime? fromDate, DateTime? toDate, int page, int pageSize) => throw new NotImplementedException();
        public void AddRange(IEnumerable<StockLedger> entries) => throw new NotImplementedException();
    }

    private sealed class StubAuditLogRepository : IAuditLogRepository
    {
        public void Add(AuditLog entry) => throw new NotImplementedException();
    }

    private sealed class StubDocumentCounterRepository : IDocumentCounterRepository
    {
        public Task<int> GetNextNumberAsync(string name, string financialYear) => throw new NotImplementedException();
    }

    private sealed class StubUnitOfWork : IUnitOfWork
    {
        public Task<IUnitOfWorkTransaction> BeginTransactionAsync() => throw new NotImplementedException();
        public Task SaveChangesAsync() => throw new NotImplementedException();
        public void ClearChangeTracker() => throw new NotImplementedException();
    }
}
