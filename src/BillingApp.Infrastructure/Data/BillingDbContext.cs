using BillingApp.Core.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Data;

public class BillingDbContext : IdentityDbContext<ApplicationUser>
{
    public BillingDbContext(DbContextOptions<BillingDbContext> options) : base(options)
    {
    }
}
