using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using BillingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace BillingApp.Infrastructure.Repositories;

public class InvoiceRepository : IInvoiceRepository
{
    private readonly BillingDbContext _dbContext;

    public InvoiceRepository(BillingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<Invoice> Items, int TotalCount)> GetPagedAsync(
        string? search,
        InvoiceStatus? status,
        InvoicePaymentStatus? paymentStatus,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize)
    {
        var query = _dbContext.Invoices
            .AsNoTracking()
            .Include(x => x.Customer)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x =>
                (x.InvoiceNumber != null && x.InvoiceNumber.Contains(term)) ||
                (x.Customer != null && x.Customer.Name.Contains(term)));
        }

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        if (paymentStatus.HasValue)
        {
            query = query.Where(x => x.PaymentStatus == paymentStatus.Value);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(x => x.InvoiceDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(x => x.InvoiceDate <= toDate.Value);
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(x => x.InvoiceDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (items, totalCount);
    }

    public Task<Invoice?> GetByIdAsync(int id)
        => _dbContext.Invoices
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.Items)
            .ThenInclude(i => i.Item)
            .FirstOrDefaultAsync(x => x.Id == id);

    public Task<Invoice?> GetByIdForUpdateAsync(int id)
        => _dbContext.Invoices
            .Include(x => x.Customer)
            .Include(x => x.Items)
            .ThenInclude(i => i.Item)
            .FirstOrDefaultAsync(x => x.Id == id);

    public Task<Invoice?> GetByIdempotencyKeyAsync(string idempotencyKey)
        => _dbContext.Invoices
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.Items)
            .ThenInclude(i => i.Item)
            .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey);

    public async Task AddAsync(Invoice invoice)
    {
        _dbContext.Invoices.Add(invoice);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"An invoice with idempotency key '{invoice.IdempotencyKey}' or number '{invoice.InvoiceNumber}' already exists.");
    }

    public async Task UpdateAsync(Invoice invoice, byte[] expectedRowVersion)
    {
        _dbContext.Entry(invoice).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            $"Invoice number '{invoice.InvoiceNumber}' already exists.",
            "The invoice was modified by another user. Please refresh and try again.");
    }

    public async Task DeleteAsync(Invoice invoice)
    {
        _dbContext.Invoices.Remove(invoice);
        await RepositoryExceptionHelper.SaveChangesWithConflictHandlingAsync(
            _dbContext,
            "Unable to delete invoice due to a conflict.",
            "The invoice was modified by another user. Please refresh and try again.");
    }

    public void SetOriginalRowVersion(Invoice invoice, byte[] expectedRowVersion)
    {
        _dbContext.Entry(invoice).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
    }
}
