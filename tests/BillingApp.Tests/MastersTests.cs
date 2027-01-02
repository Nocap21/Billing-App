using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Auth;
using BillingApp.Core.DTOs.Masters;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Tests;

public class MastersTests : IClassFixture<BillingAppWebFactory>
{
    private readonly BillingAppWebFactory _factory;

    public MastersTests(BillingAppWebFactory factory)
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

    private async Task<(CategoryDto Category, TaxRateDto TaxRate)> CreateCategoryAndTaxRateAsync(
        HttpClient adminClient,
        string suffix)
    {
        var catRes = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryDto
        {
            Name = $"Cat-{suffix}"
        });
        catRes.EnsureSuccessStatusCode();
        var category = await catRes.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(category);

        var taxRes = await adminClient.PostAsJsonAsync("/api/tax-rates", new CreateTaxRateDto
        {
            Name = $"GST-{suffix}",
            RatePercent = 18m
        });
        taxRes.EnsureSuccessStatusCode();
        var taxRate = await taxRes.Content.ReadFromJsonAsync<TaxRateDto>();
        Assert.NotNull(taxRate);

        return (category, taxRate);
    }

    [Fact]
    public async Task DuplicateItemCode_Returns409_EvenWhenInactive()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var createDto = new CreateItemDto
        {
            Code = $"ITM-{suffix}",
            Name = "Widget A",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 100m,
            SalePrice = 150m,
            ReorderLevel = 5
        };

        var firstResponse = await adminClient.PostAsJsonAsync("/api/items", createDto);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var createdItem = await firstResponse.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(createdItem);

        // Duplicate active code -> 409
        var duplicateResponse = await adminClient.PostAsJsonAsync("/api/items", createDto);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        var problem = await duplicateResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(409, problem.Status);

        // Deactivate item, then try creating with same code -> still 409
        var deactivateResponse = await adminClient.PostAsJsonAsync(
            $"/api/items/{createdItem.Id}/deactivate",
            new RowVersionRequestDto { RowVersion = createdItem.RowVersion });
        Assert.Equal(HttpStatusCode.OK, deactivateResponse.StatusCode);

        var duplicateInactiveResponse = await adminClient.PostAsJsonAsync("/api/items", createDto);
        Assert.Equal(HttpStatusCode.Conflict, duplicateInactiveResponse.StatusCode);
    }

    [Fact]
    public async Task NegativePrice_Returns400()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var response = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"NEG-{suffix}",
            Name = "Negative Price Item",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = -10m,
            SalePrice = 50m,
            ReorderLevel = 0
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateItem_NegativeReorderLevel_Returns400()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var response = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"NEGRL-{suffix}",
            Name = "Negative Reorder Item",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 10m,
            SalePrice = 50m,
            ReorderLevel = -1
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateItem_NegativeReorderLevel_Returns400()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var createResponse = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"UPDRL-{suffix}",
            Name = "Valid Reorder Item",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 10m,
            SalePrice = 50m,
            ReorderLevel = 5
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(created);

        var updateResponse = await adminClient.PutAsJsonAsync($"/api/items/{created.Id}", new UpdateItemDto
        {
            Code = created.Code,
            Name = created.Name,
            CategoryId = created.CategoryId,
            TaxRateId = created.TaxRateId,
            PurchasePrice = created.PurchasePrice,
            SalePrice = created.SalePrice,
            ReorderLevel = -1,
            RowVersion = created.RowVersion
        });

        Assert.Equal(HttpStatusCode.BadRequest, updateResponse.StatusCode);
    }

    [Fact]
    public async Task CurrentStockInRequest_IsIgnoredOnCreateAndUpdate()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var createJson = JsonSerializer.Serialize(new
        {
            code = $"STK-{suffix}",
            name = "Stock Test Item",
            categoryId = category.Id,
            taxRateId = taxRate.Id,
            purchasePrice = 10.50m,
            salePrice = 20.00m,
            reorderLevel = 2,
            currentStock = 999
        });

        var createResponse = await adminClient.PostAsync(
            "/api/items",
            new StringContent(createJson, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(created);
        Assert.Equal(0, created.CurrentStock);

        var updateJson = JsonSerializer.Serialize(new
        {
            code = created.Code,
            name = "Stock Test Item Updated",
            categoryId = category.Id,
            taxRateId = taxRate.Id,
            purchasePrice = 12.00m,
            salePrice = 25.00m,
            reorderLevel = 3,
            rowVersion = created.RowVersion,
            currentStock = 500
        });

        var updateResponse = await adminClient.PutAsync(
            $"/api/items/{created.Id}",
            new StringContent(updateJson, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(updated);
        Assert.Equal(0, updated.CurrentStock);
    }

    [Fact]
    public async Task InactiveTaxRate_IsRejectedOnItemCreate()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var deactivateTax = await adminClient.PostAsync($"/api/tax-rates/{taxRate.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivateTax.StatusCode);

        var itemResponse = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"TAX-{suffix}",
            Name = "Inactive Tax Item",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 10m,
            SalePrice = 15m,
            ReorderLevel = 1
        });

        Assert.Equal(HttpStatusCode.BadRequest, itemResponse.StatusCode);
        var problem = await itemResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("tax rate", problem.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GstinStateMismatch_Returns400_AndValidGstinStoredUppercase()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var mismatchResponse = await adminClient.PostAsJsonAsync("/api/suppliers", new CreateSupplierDto
        {
            Name = "Mismatch Supplier",
            StateCode = "29",
            Gstin = "27abcde1234f1z5"
        });
        Assert.Equal(HttpStatusCode.BadRequest, mismatchResponse.StatusCode);

        var validResponse = await adminClient.PostAsJsonAsync("/api/suppliers", new CreateSupplierDto
        {
            Name = "Valid Supplier",
            StateCode = "27",
            Gstin = "27abcde1234f1z5"
        });
        Assert.Equal(HttpStatusCode.Created, validResponse.StatusCode);
        var created = await validResponse.Content.ReadFromJsonAsync<SupplierDto>();
        Assert.NotNull(created);
        Assert.Equal("27ABCDE1234F1Z5", created.Gstin);
    }

    [Fact]
    public async Task Pagination_ReturnsCorrectTotalCount()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var prefix = $"PageTest-{Guid.NewGuid():N}";
        for (var i = 1; i <= 3; i++)
        {
            var res = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryDto
            {
                Name = $"{prefix}-{i:D2}"
            });
            res.EnsureSuccessStatusCode();
        }

        var page1 = await adminClient.GetFromJsonAsync<PagedResultDto<CategoryDto>>(
            $"/api/categories?search={Uri.EscapeDataString(prefix)}&page=1&pageSize=2");
        Assert.NotNull(page1);
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);

        var page2 = await adminClient.GetFromJsonAsync<PagedResultDto<CategoryDto>>(
            $"/api/categories?search={Uri.EscapeDataString(prefix)}&page=2&pageSize=2");
        Assert.NotNull(page2);
        Assert.Equal(3, page2.TotalCount);
        Assert.Single(page2.Items);
    }

    [Fact]
    public async Task BillingStaff_PermissionsAreEnforced()
    {
        using var staffClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.StaffEmail,
            BillingAppWebFactory.StaffPassword);

        // 403 on item create
        var itemCreate = await staffClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = "STAFF-ITEM",
            Name = "Unauthorized Item",
            CategoryId = 1,
            TaxRateId = 1,
            PurchasePrice = 10m,
            SalePrice = 12m,
            ReorderLevel = 0
        });
        Assert.Equal(HttpStatusCode.Forbidden, itemCreate.StatusCode);

        // 403 on supplier list
        var supplierList = await staffClient.GetAsync("/api/suppliers");
        Assert.Equal(HttpStatusCode.Forbidden, supplierList.StatusCode);

        // 200 on customer create, 403 on customer deactivate
        var custCreate = await staffClient.PostAsJsonAsync("/api/customers", new CreateCustomerDto
        {
            Name = $"StaffCust-{Guid.NewGuid():N}",
            StateCode = "27"
        });
        Assert.Equal(HttpStatusCode.Created, custCreate.StatusCode);
        var createdCustomer = await custCreate.Content.ReadFromJsonAsync<CustomerDto>();
        Assert.NotNull(createdCustomer);

        var custDeactivate = await staffClient.PostAsync($"/api/customers/{createdCustomer.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.Forbidden, custDeactivate.StatusCode);

        // 200 on business profile get, 403 on business profile update
        var profileGet = await staffClient.GetAsync("/api/business-profile");
        Assert.Equal(HttpStatusCode.OK, profileGet.StatusCode);

        var profileUpdate = await staffClient.PutAsJsonAsync("/api/business-profile", new UpdateBusinessProfileDto
        {
            Name = "Blocked Update",
            StateCode = "27"
        });
        Assert.Equal(HttpStatusCode.Forbidden, profileUpdate.StatusCode);
    }

    [Fact]
    public async Task StaleRowVersion_Returns409_OnUpdateAndDeactivate()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var createResponse = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"RV-{suffix}",
            Name = "RowVersion Item",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 50m,
            SalePrice = 75m,
            ReorderLevel = 1
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(created);
        var staleRowVersion = created.RowVersion;

        // First update succeeds and rotates RowVersion
        var firstUpdate = await adminClient.PutAsJsonAsync($"/api/items/{created.Id}", new UpdateItemDto
        {
            Code = created.Code,
            Name = "RowVersion Item v2",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 55m,
            SalePrice = 80m,
            ReorderLevel = 2,
            RowVersion = staleRowVersion
        });
        Assert.Equal(HttpStatusCode.OK, firstUpdate.StatusCode);

        // Second update with stale RowVersion -> 409
        var staleUpdate = await adminClient.PutAsJsonAsync($"/api/items/{created.Id}", new UpdateItemDto
        {
            Code = created.Code,
            Name = "RowVersion Item v3",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 60m,
            SalePrice = 85m,
            ReorderLevel = 2,
            RowVersion = staleRowVersion
        });
        Assert.Equal(HttpStatusCode.Conflict, staleUpdate.StatusCode);

        // Deactivate with stale RowVersion -> 409
        var staleDeactivate = await adminClient.PostAsJsonAsync(
            $"/api/items/{created.Id}/deactivate",
            new RowVersionRequestDto { RowVersion = staleRowVersion });
        Assert.Equal(HttpStatusCode.Conflict, staleDeactivate.StatusCode);
    }

    [Fact]
    public async Task ActivateItem_WithInactiveCategoryOrTaxRate_Returns400()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (category, taxRate) = await CreateCategoryAndTaxRateAsync(adminClient, suffix);

        var createResponse = await adminClient.PostAsJsonAsync("/api/items", new CreateItemDto
        {
            Code = $"ACT-{suffix}",
            Name = "Activate Check Item",
            CategoryId = category.Id,
            TaxRateId = taxRate.Id,
            PurchasePrice = 20m,
            SalePrice = 30m,
            ReorderLevel = 1
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var item = await createResponse.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(item);

        // Deactivate item first
        var deactivateItem = await adminClient.PostAsJsonAsync(
            $"/api/items/{item.Id}/deactivate",
            new RowVersionRequestDto { RowVersion = item.RowVersion });
        Assert.Equal(HttpStatusCode.OK, deactivateItem.StatusCode);
        var deactivated = await deactivateItem.Content.ReadFromJsonAsync<ItemDto>();
        Assert.NotNull(deactivated);

        // Deactivate category
        var deactivateCategory = await adminClient.PostAsync($"/api/categories/{category.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivateCategory.StatusCode);

        // Activating item while category is inactive -> 400
        var activateWhileCatInactive = await adminClient.PostAsJsonAsync(
            $"/api/items/{item.Id}/activate",
            new RowVersionRequestDto { RowVersion = deactivated.RowVersion });
        Assert.Equal(HttpStatusCode.BadRequest, activateWhileCatInactive.StatusCode);

        // Reactivate category, deactivate tax rate -> 400
        var activateCategory = await adminClient.PostAsync($"/api/categories/{category.Id}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activateCategory.StatusCode);
        var deactivateTax = await adminClient.PostAsync($"/api/tax-rates/{taxRate.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivateTax.StatusCode);

        var activateWhileTaxInactive = await adminClient.PostAsJsonAsync(
            $"/api/items/{item.Id}/activate",
            new RowVersionRequestDto { RowVersion = deactivated.RowVersion });
        Assert.Equal(HttpStatusCode.BadRequest, activateWhileTaxInactive.StatusCode);
    }

    [Fact]
    public async Task CreateCategory_WithPaddedDescription_TrimsAndPersistsDescription()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await adminClient.PostAsJsonAsync("/api/categories", new
        {
            name = $"DescCat-{suffix}",
            description = "  Beverages & Snacks  "
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var createdDoc = await createRes.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(createdDoc);
        Assert.True(
            createdDoc.RootElement.TryGetProperty("description", out var descProp),
            "Missing 'description' property on CategoryDto.");
        Assert.Equal("Beverages & Snacks", descProp.GetString());

        var id = createdDoc.RootElement.GetProperty("id").GetInt32();
        var fetchedDoc = await adminClient.GetFromJsonAsync<JsonDocument>($"/api/categories/{id}");
        Assert.NotNull(fetchedDoc);
        Assert.True(
            fetchedDoc.RootElement.TryGetProperty("description", out var fetchedDesc),
            "Missing 'description' property on GET CategoryDto.");
        Assert.Equal("Beverages & Snacks", fetchedDesc.GetString());
    }

    [Fact]
    public async Task CreateCategory_WithWhitespaceDescription_NormalizesToNull()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await adminClient.PostAsJsonAsync("/api/categories", new
        {
            name = $"WsCat-{suffix}",
            description = "   \t  "
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var createdDoc = await createRes.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(createdDoc);
        Assert.True(
            createdDoc.RootElement.TryGetProperty("description", out var descProp),
            "Missing 'description' property on CategoryDto.");
        Assert.Equal(JsonValueKind.Null, descProp.ValueKind);
    }

    [Fact]
    public async Task UpdateCategory_WithDescription_UpdatesDescription()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await adminClient.PostAsJsonAsync("/api/categories", new
        {
            name = $"UpdCat-{suffix}"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(created);

        var updateRes = await adminClient.PutAsJsonAsync($"/api/categories/{created.Id}", new
        {
            name = created.Name,
            description = "  Updated category notes  "
        });
        Assert.Equal(HttpStatusCode.OK, updateRes.StatusCode);

        var updatedDoc = await updateRes.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(updatedDoc);
        Assert.True(
            updatedDoc.RootElement.TryGetProperty("description", out var updatedDesc),
            "Missing 'description' property on updated CategoryDto.");
        Assert.Equal("Updated category notes", updatedDesc.GetString());
    }

    [Fact]
    public async Task UpdateCategory_WithWhitespaceDescription_NormalizesToNull()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await adminClient.PostAsJsonAsync("/api/categories", new
        {
            name = $"UpdWsCat-{suffix}",
            description = "Initial notes"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(created);

        var clearRes = await adminClient.PutAsJsonAsync($"/api/categories/{created.Id}", new
        {
            name = created.Name,
            description = "    "
        });
        Assert.Equal(HttpStatusCode.OK, clearRes.StatusCode);

        var clearedDoc = await clearRes.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.NotNull(clearedDoc);
        Assert.True(
            clearedDoc.RootElement.TryGetProperty("description", out var clearedDesc),
            "Missing 'description' property on cleared CategoryDto.");
        Assert.Equal(JsonValueKind.Null, clearedDesc.ValueKind);
    }

    [Fact]
    public async Task CreateCategory_WithDescriptionOver250Chars_ReturnsBadRequest()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tooLongDescription = new string('A', 251);

        var createRes = await adminClient.PostAsJsonAsync("/api/categories", new
        {
            name = $"LongCat-{suffix}",
            description = tooLongDescription
        });

        Assert.Equal(HttpStatusCode.BadRequest, createRes.StatusCode);
    }

    [Fact]
    public async Task UpdateCategory_WithDescriptionOver250Chars_ReturnsBadRequest()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await adminClient.PostAsJsonAsync("/api/categories", new
        {
            name = $"LongUpdCat-{suffix}"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(created);

        var tooLongDescription = new string('B', 251);
        var updateRes = await adminClient.PutAsJsonAsync($"/api/categories/{created.Id}", new
        {
            name = created.Name,
            description = tooLongDescription
        });

        Assert.Equal(HttpStatusCode.BadRequest, updateRes.StatusCode);
    }

    [Fact]
    public async Task CreateCategory_WithoutDescription_RemainsSupported()
    {
        using var adminClient = await CreateAuthorizedClientAsync(
            BillingAppWebFactory.AdminEmail,
            BillingAppWebFactory.AdminPassword);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var createRes = await adminClient.PostAsJsonAsync("/api/categories", new CreateCategoryDto
        {
            Name = $"NoDescCat-{suffix}"
        });
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<CategoryDto>();
        Assert.NotNull(created);
        Assert.True(created.Id > 0);
        Assert.Equal($"NoDescCat-{suffix}", created.Name);
        Assert.True(created.IsActive);
    }
}
