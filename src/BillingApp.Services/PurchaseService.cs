using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.DTOs.Purchases;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class PurchaseService : IPurchaseService
{
    private const string PurchaseCounterName = "Purchase";

    private readonly IPurchaseRepository _purchaseRepository;
    private readonly ISupplierRepository _supplierRepository;
    private readonly IItemRepository _itemRepository;
    private readonly IStockLedgerRepository _stockLedgerRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDocumentCounterRepository _documentCounterRepository;
    private readonly IUnitOfWork _unitOfWork;

    public PurchaseService(
        IPurchaseRepository purchaseRepository,
        ISupplierRepository supplierRepository,
        IItemRepository itemRepository,
        IStockLedgerRepository stockLedgerRepository,
        IAuditLogRepository auditLogRepository,
        IDocumentCounterRepository documentCounterRepository,
        IUnitOfWork unitOfWork)
    {
        _purchaseRepository = purchaseRepository;
        _supplierRepository = supplierRepository;
        _itemRepository = itemRepository;
        _stockLedgerRepository = stockLedgerRepository;
        _auditLogRepository = auditLogRepository;
        _documentCounterRepository = documentCounterRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResultDto<PurchaseDto>> GetPagedAsync(PurchaseListQuery query)
    {
        var (search, statusText, fromDate, toDate, page, pageSize) = query.Normalize();

        PurchaseStatus? parsedStatus = null;
        if (statusText is not null)
        {
            if (!Enum.TryParse<PurchaseStatus>(statusText, ignoreCase: true, out var statusValue))
            {
                return new PagedResultDto<PurchaseDto>
                {
                    Items = [],
                    TotalCount = 0,
                    Page = page,
                    PageSize = pageSize
                };
            }

            parsedStatus = statusValue;
        }

        DateTime? utcFrom = fromDate.HasValue
            ? DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc)
            : null;
        DateTime? utcTo = toDate.HasValue
            ? DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
            : null;

        var (items, totalCount) = await _purchaseRepository.GetPagedAsync(
            search,
            parsedStatus,
            utcFrom,
            utcTo,
            page,
            pageSize);

        return new PagedResultDto<PurchaseDto>
        {
            Items = items.Select(MapToDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ServiceResult<PurchaseDto>> GetByIdAsync(int id)
    {
        var purchase = await _purchaseRepository.GetByIdAsync(id);
        return purchase is null
            ? ServiceResult<PurchaseDto>.NotFound($"Purchase {id} was not found.")
            : ServiceResult<PurchaseDto>.Ok(MapToDto(purchase));
    }

    public async Task<ServiceResult<PurchaseDto>> CreateAsync(CreatePurchaseDto request)
    {
        var validation = await ValidateAndBuildLinesAsync(request.SupplierId, request.Items);
        if (validation.Error is not null)
        {
            return ServiceResult<PurchaseDto>.BadRequest(validation.Error);
        }

        var now = DateTime.UtcNow;
        var (lines, subTotal, taxTotal, grandTotal) = validation.Result;

        var purchase = new Purchase
        {
            PurchaseNumber = null,
            SupplierId = request.SupplierId,
            PurchaseDate = NormalizeUtc(request.PurchaseDate),
            SupplierInvoiceNumber = TrimOrNull(request.SupplierInvoiceNumber),
            Status = PurchaseStatus.Draft,
            SubTotal = subTotal,
            TaxTotal = taxTotal,
            GrandTotal = grandTotal,
            Notes = TrimOrNull(request.Notes),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Items = lines
        };

        try
        {
            await _purchaseRepository.AddAsync(purchase);
            var created = await _purchaseRepository.GetByIdAsync(purchase.Id);
            return ServiceResult<PurchaseDto>.Created(MapToDto(created ?? purchase));
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<PurchaseDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<PurchaseDto>> UpdateAsync(int id, UpdatePurchaseDto request)
    {
        if (!TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return ServiceResult<PurchaseDto>.BadRequest("A valid RowVersion is required.");
        }

        var purchase = await _purchaseRepository.GetByIdForUpdateAsync(id);
        if (purchase is null)
        {
            return ServiceResult<PurchaseDto>.NotFound($"Purchase {id} was not found.");
        }

        if (purchase.Status != PurchaseStatus.Draft)
        {
            return ServiceResult<PurchaseDto>.Conflict("Only draft purchases can be edited.");
        }

        var validation = await ValidateAndBuildLinesAsync(request.SupplierId, request.Items);
        if (validation.Error is not null)
        {
            return ServiceResult<PurchaseDto>.BadRequest(validation.Error);
        }

        var (lines, subTotal, taxTotal, grandTotal) = validation.Result;

        purchase.SupplierId = request.SupplierId;
        purchase.PurchaseDate = NormalizeUtc(request.PurchaseDate);
        purchase.SupplierInvoiceNumber = TrimOrNull(request.SupplierInvoiceNumber);
        purchase.Notes = TrimOrNull(request.Notes);
        purchase.SubTotal = subTotal;
        purchase.TaxTotal = taxTotal;
        purchase.GrandTotal = grandTotal;
        purchase.UpdatedAtUtc = DateTime.UtcNow;

        purchase.Items.Clear();
        foreach (var line in lines)
        {
            purchase.Items.Add(line);
        }

        try
        {
            await _purchaseRepository.UpdateAsync(purchase, expectedRowVersion);
            var updated = await _purchaseRepository.GetByIdAsync(purchase.Id);
            return ServiceResult<PurchaseDto>.Ok(MapToDto(updated ?? purchase));
        }
        catch (ConcurrencyConflictException ex)
        {
            return ServiceResult<PurchaseDto>.Conflict(ex.Message);
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<PurchaseDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<bool>> DeleteDraftAsync(int id)
    {
        var purchase = await _purchaseRepository.GetByIdForUpdateAsync(id);
        if (purchase is null)
        {
            return ServiceResult<bool>.NotFound($"Purchase {id} was not found.");
        }

        if (purchase.Status != PurchaseStatus.Draft)
        {
            return ServiceResult<bool>.Conflict("Only draft purchases can be deleted.");
        }

        try
        {
            await _purchaseRepository.DeleteAsync(purchase);
            return ServiceResult<bool>.Ok(true);
        }
        catch (ConcurrencyConflictException ex)
        {
            return ServiceResult<bool>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<PurchaseDto>> PostAsync(int id, RowVersionRequestDto request, string userId)
    {
        if (!TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return ServiceResult<PurchaseDto>.BadRequest("A valid RowVersion is required.");
        }

        const int maxAttempts = 3;
        string lastConflictMessage = "The purchase could not be posted due to a concurrency conflict. Please refresh and try again.";

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await TryPostOnceAsync(id, expectedRowVersion, userId);
            }
            catch (ConcurrencyConflictException ex)
            {
                lastConflictMessage = ex.Message;
                _unitOfWork.ClearChangeTracker();
            }
            catch (DuplicateRecordException ex)
            {
                lastConflictMessage = ex.Message;
                _unitOfWork.ClearChangeTracker();
            }
        }

        return ServiceResult<PurchaseDto>.Conflict(lastConflictMessage);
    }

    private async Task<ServiceResult<PurchaseDto>> TryPostOnceAsync(
        int id,
        byte[] expectedRowVersion,
        string userId)
    {
        await using var transaction = await _unitOfWork.BeginTransactionAsync();

        var purchase = await _purchaseRepository.GetByIdForUpdateAsync(id);
        if (purchase is null)
        {
            return ServiceResult<PurchaseDto>.NotFound($"Purchase {id} was not found.");
        }

        if (purchase.Status != PurchaseStatus.Draft)
        {
            return ServiceResult<PurchaseDto>.Conflict("Only draft purchases can be posted.");
        }

        if (purchase.Items.Count == 0)
        {
            return ServiceResult<PurchaseDto>.BadRequest("At least one purchase line is required to post.");
        }

        if (purchase.Supplier is null || !purchase.Supplier.IsActive)
        {
            return ServiceResult<PurchaseDto>.BadRequest("Supplier must be active to post the purchase.");
        }

        var itemIds = purchase.Items.Select(x => x.ItemId).ToList();
        var items = await _itemRepository.GetByIdsForUpdateAsync(itemIds);
        var itemsById = items.ToDictionary(x => x.Id);

        foreach (var line in purchase.Items)
        {
            if (!itemsById.TryGetValue(line.ItemId, out var item) || !item.IsActive)
            {
                var label = item is not null ? $"'{item.Code} - {item.Name}'" : $"ID {line.ItemId}";
                return ServiceResult<PurchaseDto>.BadRequest($"Item {label} is inactive or missing and cannot be posted.");
            }
        }

        var now = DateTime.UtcNow;
        var financialYear = GetIndiaFinancialYear(purchase.PurchaseDate);
        var sequenceNumber = await _documentCounterRepository.GetNextNumberAsync(PurchaseCounterName, financialYear);
        var purchaseNumber = $"PUR-{financialYear}-{sequenceNumber:D4}";

        _purchaseRepository.SetOriginalRowVersion(purchase, expectedRowVersion);
        purchase.PurchaseNumber = purchaseNumber;
        purchase.Status = PurchaseStatus.Posted;
        purchase.PostedAtUtc = now;
        purchase.UpdatedAtUtc = now;

        var ledgerEntries = new List<StockLedger>();
        foreach (var line in purchase.Items)
        {
            var item = itemsById[line.ItemId];
            _itemRepository.SetOriginalRowVersion(item, item.RowVersion);
            item.CurrentStock += line.Quantity;
            item.UpdatedAtUtc = now;

            ledgerEntries.Add(new StockLedger
            {
                ItemId = item.Id,
                MovementType = StockMovementType.PurchaseIn,
                QuantityChange = line.Quantity,
                BalanceAfter = item.CurrentStock,
                ReferenceType = nameof(Purchase),
                ReferenceId = purchase.Id,
                CreatedByUserId = userId,
                CreatedAtUtc = now
            });
        }

        _stockLedgerRepository.AddRange(ledgerEntries);
        _auditLogRepository.Add(new AuditLog
        {
            EntityName = nameof(Purchase),
            EntityId = purchase.Id,
            Action = "Post",
            UserId = userId,
            CreatedAtUtc = now,
            Details = $"Posted purchase {purchaseNumber} (GrandTotal: {purchase.GrandTotal:F2})."
        });

        try
        {
            await _unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        var posted = await _purchaseRepository.GetByIdAsync(purchase.Id);
        return ServiceResult<PurchaseDto>.Ok(MapToDto(posted ?? purchase));
    }

    public async Task<ServiceResult<PurchaseDto>> CancelAsync(int id, CancelPurchaseDto request, string userId)
    {
        if (!TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return ServiceResult<PurchaseDto>.BadRequest("A valid RowVersion is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return ServiceResult<PurchaseDto>.BadRequest("Cancel reason is required.");
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync();

        var purchase = await _purchaseRepository.GetByIdForUpdateAsync(id);
        if (purchase is null)
        {
            return ServiceResult<PurchaseDto>.NotFound($"Purchase {id} was not found.");
        }

        if (purchase.Status != PurchaseStatus.Posted)
        {
            return ServiceResult<PurchaseDto>.Conflict("Only posted purchases can be cancelled.");
        }

        var itemIds = purchase.Items.Select(x => x.ItemId).ToList();
        var items = await _itemRepository.GetByIdsForUpdateAsync(itemIds);
        var itemsById = items.ToDictionary(x => x.Id);

        var insufficientItems = new List<string>();
        foreach (var line in purchase.Items)
        {
            if (!itemsById.TryGetValue(line.ItemId, out var item))
            {
                insufficientItems.Add($"Item ID {line.ItemId} (missing)");
                continue;
            }

            if (item.CurrentStock - line.Quantity < 0)
            {
                insufficientItems.Add($"{item.Code} - {item.Name} (available: {item.CurrentStock}, reversal: {line.Quantity})");
            }
        }

        if (insufficientItems.Count > 0)
        {
            return ServiceResult<PurchaseDto>.Conflict(
                $"Cannot cancel purchase because stock would go below zero for: {string.Join("; ", insufficientItems)}.");
        }

        var now = DateTime.UtcNow;
        var trimmedReason = request.Reason.Trim();

        _purchaseRepository.SetOriginalRowVersion(purchase, expectedRowVersion);
        purchase.Status = PurchaseStatus.Cancelled;
        purchase.CancelledAtUtc = now;
        purchase.CancelReason = trimmedReason;
        purchase.UpdatedAtUtc = now;

        var ledgerEntries = new List<StockLedger>();
        foreach (var line in purchase.Items)
        {
            var item = itemsById[line.ItemId];
            _itemRepository.SetOriginalRowVersion(item, item.RowVersion);
            item.CurrentStock -= line.Quantity;
            item.UpdatedAtUtc = now;

            ledgerEntries.Add(new StockLedger
            {
                ItemId = item.Id,
                MovementType = StockMovementType.PurchaseCancelOut,
                QuantityChange = -line.Quantity,
                BalanceAfter = item.CurrentStock,
                ReferenceType = nameof(Purchase),
                ReferenceId = purchase.Id,
                CreatedByUserId = userId,
                CreatedAtUtc = now
            });
        }

        _stockLedgerRepository.AddRange(ledgerEntries);
        _auditLogRepository.Add(new AuditLog
        {
            EntityName = nameof(Purchase),
            EntityId = purchase.Id,
            Action = "Cancel",
            UserId = userId,
            CreatedAtUtc = now,
            Details = $"Cancelled purchase {purchase.PurchaseNumber}: {trimmedReason}"
        });

        try
        {
            await _unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (ConcurrencyConflictException ex)
        {
            await transaction.RollbackAsync();
            return ServiceResult<PurchaseDto>.Conflict(ex.Message);
        }

        var cancelled = await _purchaseRepository.GetByIdAsync(purchase.Id);
        return ServiceResult<PurchaseDto>.Ok(MapToDto(cancelled ?? purchase));
    }

    private async Task<((List<PurchaseItem> Lines, decimal SubTotal, decimal TaxTotal, decimal GrandTotal) Result, string? Error)>
        ValidateAndBuildLinesAsync(int supplierId, IReadOnlyList<SavePurchaseItemDto> requestItems)
    {
        var supplier = await _supplierRepository.GetByIdAsync(supplierId);
        if (supplier is null || !supplier.IsActive)
        {
            return (default, "Supplier must exist and be active.");
        }

        if (requestItems is null || requestItems.Count == 0)
        {
            return (default, "At least one purchase line is required.");
        }

        var seenItemIds = new HashSet<int>();
        foreach (var line in requestItems)
        {
            if (line.Quantity <= 0)
            {
                return (default, "Line quantity must be greater than zero.");
            }

            if (line.UnitPrice < 0m)
            {
                return (default, "Line unit price must be zero or greater.");
            }

            if (!seenItemIds.Add(line.ItemId))
            {
                return (default, "Duplicate items are not allowed in a single purchase.");
            }
        }

        var items = await _itemRepository.GetByIdsForUpdateAsync(seenItemIds);
        var itemsById = items.ToDictionary(x => x.Id);

        var builtLines = new List<PurchaseItem>(requestItems.Count);
        foreach (var line in requestItems)
        {
            if (!itemsById.TryGetValue(line.ItemId, out var item) || !item.IsActive)
            {
                return (default, $"Item {line.ItemId} must exist and be active.");
            }

            if (item.TaxRate is null)
            {
                return (default, $"Tax rate is missing for item '{item.Code} - {item.Name}'.");
            }

            var unitPrice = RoundMoney(line.UnitPrice);
            var taxRatePercent = item.TaxRate.RatePercent;
            var lineSubTotal = RoundMoney(line.Quantity * unitPrice);
            var lineTax = RoundMoney(lineSubTotal * (taxRatePercent / 100m));
            var lineTotal = RoundMoney(lineSubTotal + lineTax);

            builtLines.Add(new PurchaseItem
            {
                ItemId = item.Id,
                Quantity = line.Quantity,
                UnitPrice = unitPrice,
                TaxRatePercent = taxRatePercent,
                LineSubTotal = lineSubTotal,
                LineTax = lineTax,
                LineTotal = lineTotal
            });
        }

        var subTotal = RoundMoney(builtLines.Sum(x => x.LineSubTotal));
        var taxTotal = RoundMoney(builtLines.Sum(x => x.LineTax));
        var grandTotal = RoundMoney(subTotal + taxTotal);

        return ((builtLines, subTotal, taxTotal, grandTotal), null);
    }

    private static decimal RoundMoney(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static DateTime NormalizeUtc(DateTime dateTime)
    {
        return dateTime.Kind switch
        {
            DateTimeKind.Utc => dateTime,
            DateTimeKind.Local => dateTime.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
        };
    }

    private static string GetIndiaFinancialYear(DateTime utcDate)
    {
        var istZone = GetIndiaTimeZone();
        var normalizedUtc = DateTime.SpecifyKind(utcDate, DateTimeKind.Utc);
        var istDate = TimeZoneInfo.ConvertTimeFromUtc(normalizedUtc, istZone);
        var startYear = istDate.Month >= 4 ? istDate.Year : istDate.Year - 1;
        var endYearShort = (startYear + 1) % 100;
        return $"{startYear}-{endYearShort:D2}";
    }

    private static TimeZoneInfo GetIndiaTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromHours(5.5), "India Standard Time", "IST");
            }
        }
    }

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool TryDecodeRowVersion(string? encoded, out byte[] rowVersion)
    {
        if (string.IsNullOrWhiteSpace(encoded))
        {
            rowVersion = [];
            return false;
        }

        try
        {
            rowVersion = Convert.FromBase64String(encoded);
            return rowVersion.Length > 0;
        }
        catch (FormatException)
        {
            rowVersion = [];
            return false;
        }
    }

    private static PurchaseDto MapToDto(Purchase purchase) => new()
    {
        Id = purchase.Id,
        PurchaseNumber = purchase.PurchaseNumber,
        SupplierId = purchase.SupplierId,
        SupplierName = purchase.Supplier?.Name ?? string.Empty,
        PurchaseDate = purchase.PurchaseDate,
        SupplierInvoiceNumber = purchase.SupplierInvoiceNumber,
        Status = purchase.Status.ToString(),
        SubTotal = purchase.SubTotal,
        TaxTotal = purchase.TaxTotal,
        GrandTotal = purchase.GrandTotal,
        Notes = purchase.Notes,
        PostedAtUtc = purchase.PostedAtUtc,
        CancelledAtUtc = purchase.CancelledAtUtc,
        CancelReason = purchase.CancelReason,
        CreatedAtUtc = purchase.CreatedAtUtc,
        UpdatedAtUtc = purchase.UpdatedAtUtc,
        RowVersion = Convert.ToBase64String(purchase.RowVersion),
        Items = purchase.Items
            .OrderBy(x => x.Id)
            .Select(x => new PurchaseItemDto
            {
                Id = x.Id,
                ItemId = x.ItemId,
                ItemCode = x.Item?.Code ?? string.Empty,
                ItemName = x.Item?.Name ?? string.Empty,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                TaxRatePercent = x.TaxRatePercent,
                LineSubTotal = x.LineSubTotal,
                LineTax = x.LineTax,
                LineTotal = x.LineTotal
            })
            .ToList()
    };
}
