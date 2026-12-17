using BillingApp.Core.Constants;
using BillingApp.Core.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BillingApp.Infrastructure.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        bool isDevelopment)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!roleResult.Succeeded)
                {
                    var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to create role '{roleName}': {errors}");
                }
            }
        }

        await EnsureUserAsync(
            userManager,
            configuration["Seed:Admin:Email"],
            configuration["Seed:Admin:Password"],
            AppRoles.Admin,
            "Seed:Admin");

        if (isDevelopment)
        {
            await EnsureUserAsync(
                userManager,
                configuration["Seed:BillingStaff:Email"],
                configuration["Seed:BillingStaff:Password"],
                AppRoles.BillingStaff,
                "Seed:BillingStaff");
        }

        var dbContext = serviceProvider.GetRequiredService<BillingDbContext>();
        if (!await dbContext.BusinessProfiles.AnyAsync())
        {
            var now = DateTime.UtcNow;
            dbContext.BusinessProfiles.Add(new BusinessProfile
            {
                Name = "My Business",
                StateCode = "27",
                Address = string.Empty,
                Gstin = null,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
            await dbContext.SaveChangesAsync();
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string? email,
        string? password,
        string role,
        string configSection)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                $"Missing '{configSection}:Email' or '{configSection}:Password' in configuration. Set them with dotnet user-secrets.");
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to seed user '{email}': {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign role '{role}' to '{email}': {errors}");
            }
        }
    }
}
