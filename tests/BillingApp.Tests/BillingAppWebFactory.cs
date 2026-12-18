using BillingApp.Core.Entities;
using BillingApp.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BillingApp.Tests;

public class BillingAppWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@billing.test";
    public const string AdminPassword = "Admin@TestPassword123!";
    public const string StaffEmail = "staff@billing.test";
    public const string StaffPassword = "Staff@TestPassword123!";

    private readonly string _connectionString = $"Data Source=BillingAppTest_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
    private SqliteConnection? _connection;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "TestOnlySigningKeyThatIsAtLeast32BytesLong!",
                ["Jwt:Issuer"] = "BillingApp",
                ["Jwt:Audience"] = "BillingApp.Client",
                ["Seed:Admin:Email"] = AdminEmail,
                ["Seed:Admin:Password"] = AdminPassword,
                ["Seed:BillingStaff:Email"] = StaffEmail,
                ["Seed:BillingStaff:Password"] = StaffPassword
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<BillingDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<BillingDbContext>>();

            services.AddDbContext<BillingDbContext>(options =>
                options.UseSqlite(_connectionString)
                    .AddInterceptors(new SqliteRowVersionInterceptor())
                    .ReplaceService<IModelCustomizer, SqliteRowVersionModelCustomizer>());
        });
    }

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection(_connectionString);
        await _connection.OpenAsync();
    }

    public new async Task DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
        await base.DisposeAsync();
    }

    private sealed class SqliteRowVersionModelCustomizer : RelationalModelCustomizer
    {
        public SqliteRowVersionModelCustomizer(ModelCustomizerDependencies dependencies)
            : base(dependencies)
        {
        }

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);

            modelBuilder.Entity<Item>()
                .Property(x => x.RowVersion)
                .ValueGeneratedNever()
                .IsConcurrencyToken();

            modelBuilder.Entity<Purchase>()
                .Property(x => x.RowVersion)
                .ValueGeneratedNever()
                .IsConcurrencyToken();

            modelBuilder.Entity<DocumentCounter>()
                .Property(x => x.RowVersion)
                .ValueGeneratedNever()
                .IsConcurrencyToken();

            modelBuilder.Entity<Invoice>()
                .Property(x => x.RowVersion)
                .ValueGeneratedNever()
                .IsConcurrencyToken();

            modelBuilder.Entity<Payment>()
                .Property(x => x.RowVersion)
                .ValueGeneratedNever()
                .IsConcurrencyToken();

            // SQLite stores decimal as TEXT, so numeric CHECK comparison must cast to REAL
            modelBuilder.Entity<Invoice>()
                .ToTable("Invoices", t =>
                    t.HasCheckConstraint(
                        "CK_Invoices_PaidAmount_Range",
                        "CAST([PaidAmount] AS REAL) >= 0 AND CAST([PaidAmount] AS REAL) <= CAST([GrandTotal] AS REAL)"));
        }
    }

    private sealed class SqliteRowVersionInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            UpdateRowVersions(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            UpdateRowVersions(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        private static void UpdateRowVersions(DbContext? context)
        {
            if (context is null)
            {
                return;
            }

            UpdateEntityRowVersions<Item>(context, e => e.RowVersion, (e, v) => e.RowVersion = v, x => x.RowVersion);
            UpdateEntityRowVersions<Purchase>(context, e => e.RowVersion, (e, v) => e.RowVersion = v, x => x.RowVersion);
            UpdateEntityRowVersions<DocumentCounter>(context, e => e.RowVersion, (e, v) => e.RowVersion = v, x => x.RowVersion);
            UpdateEntityRowVersions<Invoice>(context, e => e.RowVersion, (e, v) => e.RowVersion = v, x => x.RowVersion);
            UpdateEntityRowVersions<Payment>(context, e => e.RowVersion, (e, v) => e.RowVersion = v, x => x.RowVersion);
        }

        private static void UpdateEntityRowVersions<TEntity>(
            DbContext context,
            Func<TEntity, byte[]> getter,
            Action<TEntity, byte[]> setter,
            System.Linq.Expressions.Expression<Func<TEntity, byte[]>> propExpr)
            where TEntity : class
        {
            foreach (var entry in context.ChangeTracker.Entries<TEntity>())
            {
                if (entry.State == EntityState.Added)
                {
                    setter(entry.Entity, Guid.NewGuid().ToByteArray()[..8]);
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Property(propExpr).CurrentValue = Guid.NewGuid().ToByteArray()[..8];
                }
            }
        }
    }
}
