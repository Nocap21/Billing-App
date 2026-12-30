using BillingApp.Core.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BillingApp.Core.DTOs.Auth;
using BillingApp.Core.DTOs.Masters;

namespace BillingApp.Tests;

public class CustomersTests : IClassFixture<BillingAppWebFactory>
{
    private readonly BillingAppWebFactory _factory;

    public CustomersTests(BillingAppWebFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateAuthorizedClientAsync()
    {
        var client = _factory.CreateClient();

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = BillingAppWebFactory.AdminEmail,
            Password = BillingAppWebFactory.AdminPassword
        });

        loginResponse.EnsureSuccessStatusCode();

        var loginBody = await loginResponse.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(loginBody);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", loginBody.Token);

        return client;
    }

    [Fact]
    public async Task SearchByPhoneNumber_ReturnsMatchingCustomer()
    {
        using var client = await CreateAuthorizedClientAsync();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        const string phone = "9876543210";

        var createResponse = await client.PostAsJsonAsync("/api/customers", new CreateCustomerDto
        {
            Name = $"Phone Search Customer {suffix}",
            Phone = phone,
            Email = $"customer-{suffix}@billing.test",
            StateCode = "27"
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var createdCustomer = await createResponse.Content.ReadFromJsonAsync<CustomerDto>();
        Assert.NotNull(createdCustomer);

        var searchResponse = await client.GetAsync("/api/customers?page=1&pageSize=10&search=98765");

        searchResponse.EnsureSuccessStatusCode();

        var result = await searchResponse.Content.ReadFromJsonAsync<PagedResultDto<CustomerDto>>();
        Assert.NotNull(result);

        Assert.Contains(result.Items, customer => customer.Id == createdCustomer.Id);
    }
}
