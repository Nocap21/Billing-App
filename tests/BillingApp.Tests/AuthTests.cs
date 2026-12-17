using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BillingApp.Core.Constants;
using BillingApp.Core.DTOs.Auth;
using Microsoft.AspNetCore.Mvc;

namespace BillingApp.Tests;

public class AuthTests : IClassFixture<BillingAppWebFactory>
{
    private readonly BillingAppWebFactory _factory;

    public AuthTests(BillingAppWebFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ValidLogin_ReturnsTokenWithCorrectRole()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = BillingAppWebFactory.AdminEmail,
            Password = BillingAppWebFactory.AdminPassword
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrWhiteSpace(body.Token));
        Assert.Equal(BillingAppWebFactory.AdminEmail, body.Email);
        Assert.Equal(AppRoles.Admin, body.Role);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body.Token);
        var roleClaim = jwt.Claims.FirstOrDefault(c => c.Type == "role")?.Value;
        Assert.Equal(AppRoles.Admin, roleClaim);
    }

    [Fact]
    public async Task WrongPasswordAndUnknownEmail_ReturnSame401ProblemDetails()
    {
        using var client = _factory.CreateClient();

        var wrongPasswordResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = BillingAppWebFactory.StaffEmail,
            Password = "WrongPassword123!"
        });

        var unknownEmailResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = "nobody@billing.test",
            Password = "WrongPassword123!"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPasswordResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmailResponse.StatusCode);

        var wrongPasswordProblem = await wrongPasswordResponse.Content.ReadFromJsonAsync<ProblemDetails>();
        var unknownEmailProblem = await unknownEmailResponse.Content.ReadFromJsonAsync<ProblemDetails>();

        Assert.NotNull(wrongPasswordProblem);
        Assert.NotNull(unknownEmailProblem);
        Assert.Equal("Invalid email or password.", wrongPasswordProblem.Detail);
        Assert.Equal("Invalid email or password.", unknownEmailProblem.Detail);
    }

    [Fact]
    public async Task AccountLocksAfter5FailedAttempts_ThenCorrectPasswordFails()
    {
        // Use a dedicated factory instance so lockout state does not affect other tests
        await using var isolatedFactory = new BillingAppWebFactory();
        await isolatedFactory.InitializeAsync();
        using var client = isolatedFactory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var failedAttempt = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
            {
                Email = BillingAppWebFactory.StaffEmail,
                Password = "WrongPassword123!"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, failedAttempt.StatusCode);
        }

        var lockedAttempt = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = BillingAppWebFactory.StaffEmail,
            Password = BillingAppWebFactory.StaffPassword
        });

        Assert.Equal(HttpStatusCode.Unauthorized, lockedAttempt.StatusCode);
        var problem = await lockedAttempt.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("Invalid email or password.", problem.Detail);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AdminCheck_BillingStaffGets403_AdminGets200()
    {
        using var client = _factory.CreateClient();

        var staffLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = BillingAppWebFactory.StaffEmail,
            Password = BillingAppWebFactory.StaffPassword
        });
        Assert.Equal(HttpStatusCode.OK, staffLogin.StatusCode);
        var staffBody = await staffLogin.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(staffBody);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", staffBody.Token);
        var staffCheck = await client.GetAsync("/api/auth/admin-check");
        Assert.Equal(HttpStatusCode.Forbidden, staffCheck.StatusCode);

        var adminLogin = await client.PostAsJsonAsync("/api/auth/login", new LoginRequestDto
        {
            Email = BillingAppWebFactory.AdminEmail,
            Password = BillingAppWebFactory.AdminPassword
        });
        var adminBody = await adminLogin.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(adminBody);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", adminBody.Token);
        var adminCheck = await client.GetAsync("/api/auth/admin-check");
        Assert.Equal(HttpStatusCode.OK, adminCheck.StatusCode);
    }
}
