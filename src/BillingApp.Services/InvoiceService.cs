using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Invoices;
using BillingApp.Core.DTOs.Masters;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class InvoiceService : IInvoiceService
{
    private const string InvoiceCounterName = "Invoice";

    private readonly IInvoiceRepository _invoiceRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IBusinessProfileRepository _businessProfileRepository;
    private readonly IItemRepository _itemRepository;
    private readonly IStockLedgerRepository _stockLedgerRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IDocumentCounterRepository _documentCounterRepository;
    private readonly IUnitOfWork _unitOfWork;

    public InvoiceService(
        IInvoiceRepository invoiceRepository,
        ICustomerRepository customerRepository,
        IBusinessProfileRepository businessProfileRepository,
        IItemRepository itemRepository,
        IStockLedgerRepository stockLedgerRepository,
        IAuditLogRepository auditLogRepository,
        IDocumentCounterRepository documentCounterRepository,
        IUnitOfWork unitOfWork)
    {
        _invoiceRepository = invoiceRepository;
        _customerRepository = customerRepository;
        _businessProfileRepository = businessProfileRepository;
        _itemRepository = itemRepository;
        _stockLedgerRepository = stockLedgerRepository;
        _auditLogRepository = auditLogRepository;
        _documentCounterRepository = documentCounterRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<PagedResultDto<InvoiceListItemDto>> GetPagedAsync(InvoiceListQuery query)
    {
        var (search, statusText, paymentStatusText, fromDate, toDate, page, pageSize) = query.Normalize();

        InvoiceStatus? parsedStatus = null;
        if (statusText is not null)
        {
            if (!Enum.TryParse<InvoiceStatus>(statusText, ignoreCase: true, out var statusValue))
            {
                return EmptyPage(page, pageSize);
            }

            parsedStatus = statusValue;
        }

        InvoicePaymentStatus? parsedPaymentStatus = null;
        if (paymentStatusText is not null)
        {
            if (!Enum.TryParse<InvoicePaymentStatus>(paymentStatusText, ignoreCase: true, out var paymentStatusValue))
            {
                return EmptyPage(page, pageSize);
            }

            parsedPaymentStatus = paymentStatusValue;
        }

        var (utcFrom, utcTo) = DocumentHelpers.BuildDateRangeUtc(fromDate, toDate);
        var (items, totalCount) = await _invoiceRepository.GetPagedAsync(
            search,
            parsedStatus,
            parsedPaymentStatus,
            utcFrom,
            utcTo,
            page,
            pageSize);

        return new PagedResultDto<InvoiceListItemDto>
        {
            Items = items.Select(MapToListItemDto).ToList(),
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<ServiceResult<InvoiceDto>> GetByIdAsync(int id)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(id);
        return invoice is null
            ? ServiceResult<InvoiceDto>.NotFound($"Invoice {id} was not found.")
            : ServiceResult<InvoiceDto>.Ok(MapToDto(invoice));
    }

    public async Task<ServiceResult<InvoiceDto>> CreateAsync(CreateInvoiceDto request)
    {
        var idempotencyKey = DocumentHelpers.TrimOrNull(request.IdempotencyKey);
        if (idempotencyKey is null)
        {
            return ServiceResult<InvoiceDto>.BadRequest("IdempotencyKey is required.");
        }

        var existingByKey = await _invoiceRepository.GetByIdempotencyKeyAsync(idempotencyKey);
        if (existingByKey is not null)
        {
            return await ValidateIdempotentReplayAsync(existingByKey, request);
        }

        var validation = await ValidateAndBuildLinesAsync(request.CustomerId, request.Items);
        if (validation.Error is not null)
        {
            return ServiceResult<InvoiceDto>.BadRequest(validation.Error);
        }

        var now = DateTime.UtcNow;
        var built = validation.Result;

        var invoice = new Invoice
        {
            InvoiceNumber = null,
            CustomerId = request.CustomerId,
            InvoiceDate = DocumentHelpers.NormalizeUtc(request.InvoiceDate),
            PlaceOfSupplyStateCode = built.PlaceOfSupplyStateCode,
            IsInterState = built.IsInterState,
            Status = InvoiceStatus.Draft,
            PaymentStatus = InvoicePaymentStatus.Unpaid,
            SubTotal = built.SubTotal,
            CgstTotal = built.CgstTotal,
            SgstTotal = built.SgstTotal,
            IgstTotal = built.IgstTotal,
            GrandTotal = built.GrandTotal,
            PaidAmount = 0m,
            IdempotencyKey = idempotencyKey,
            Notes = DocumentHelpers.TrimOrNull(request.Notes),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Items = built.Lines
        };

        try
        {
            await _invoiceRepository.AddAsync(invoice);
            var created = await _invoiceRepository.GetByIdAsync(invoice.Id);
            return ServiceResult<InvoiceDto>.Created(MapToDto(created ?? invoice));
        }
        catch (DuplicateRecordException ex)
        {
            _unitOfWork.ClearChangeTracker();
            var raced = await _invoiceRepository.GetByIdempotencyKeyAsync(idempotencyKey);
            if (raced is not null)
            {
                return await ValidateIdempotentReplayAsync(raced, request);
            }

            return ServiceResult<InvoiceDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<InvoiceDto>> UpdateAsync(int id, UpdateInvoiceDto request)
    {
        if (!DocumentHelpers.TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return ServiceResult<InvoiceDto>.BadRequest("A valid RowVersion is required.");
        }

        var invoice = await _invoiceRepository.GetByIdForUpdateAsync(id);
        if (invoice is null)
        {
            return ServiceResult<InvoiceDto>.NotFound($"Invoice {id} was not found.");
        }

        if (invoice.Status != InvoiceStatus.Draft)
        {
            return ServiceResult<InvoiceDto>.Conflict("Only draft invoices can be edited.");
        }

        var validation = await ValidateAndBuildLinesAsync(request.CustomerId, request.Items);
        if (validation.Error is not null)
        {
            return ServiceResult<InvoiceDto>.BadRequest(validation.Error);
        }

        var built = validation.Result;

        invoice.CustomerId = request.CustomerId;
        invoice.InvoiceDate = DocumentHelpers.NormalizeUtc(request.InvoiceDate);
        invoice.PlaceOfSupplyStateCode = built.PlaceOfSupplyStateCode;
        invoice.IsInterState = built.IsInterState;
        invoice.Notes = DocumentHelpers.TrimOrNull(request.Notes);
        invoice.SubTotal = built.SubTotal;
        invoice.CgstTotal = built.CgstTotal;
        invoice.SgstTotal = built.SgstTotal;
        invoice.IgstTotal = built.IgstTotal;
        invoice.GrandTotal = built.GrandTotal;
        invoice.UpdatedAtUtc = DateTime.UtcNow;

        invoice.Items.Clear();
        foreach (var line in built.Lines)
        {
            invoice.Items.Add(line);
        }

        try
        {
            await _invoiceRepository.UpdateAsync(invoice, expectedRowVersion);
            var updated = await _invoiceRepository.GetByIdAsync(invoice.Id);
            return ServiceResult<InvoiceDto>.Ok(MapToDto(updated ?? invoice));
        }
        catch (ConcurrencyConflictException ex)
        {
            return ServiceResult<InvoiceDto>.Conflict(ex.Message);
        }
        catch (DuplicateRecordException ex)
        {
            return ServiceResult<InvoiceDto>.Conflict(ex.Message);
        }
    }

    public async Task<ServiceResult<bool>> DeleteDraftAsync(int id)
    {
        var invoice = await _invoiceRepository.GetByIdForUpdateAsync(id);
        if (invoice is null)
        {
            return ServiceResult<bool>.NotFound($"Invoice {id} was not found.");
        }

        if (invoice.Status != InvoiceStatus.Draft)
        {
            return ServiceResult<bool>.Conflict("Only draft invoices can be deleted.");
        }

        try
        {
            await _invoiceRepository.DeleteAsync(invoice);
            return ServiceResult<bool>.Ok(true);
        }
        catch (ConcurrencyConflictException ex)
        {
            return ServiceResult<bool>.Conflict(ex.Message);
        }
    }

    public Task<ServiceResult<InvoiceDto>> FinalizeAsync(int id, RowVersionRequestDto request, string userId)
    {
        if (!DocumentHelpers.TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return Task.FromResult(ServiceResult<InvoiceDto>.BadRequest("A valid RowVersion is required."));
        }

        return DocumentHelpers.ExecuteWithRetryAsync(
            _unitOfWork,
            () => TryFinalizeOnceAsync(id, expectedRowVersion, userId),
            "The invoice could not be finalized due to a concurrency conflict. Please refresh and try again.");
    }

    private async Task<ServiceResult<InvoiceDto>> TryFinalizeOnceAsync(
        int id,
        byte[] expectedRowVersion,
        string userId)
    {
        await using var transaction = await _unitOfWork.BeginTransactionAsync();

        var invoice = await _invoiceRepository.GetByIdForUpdateAsync(id);
        if (invoice is null)
        {
            return ServiceResult<InvoiceDto>.NotFound($"Invoice {id} was not found.");
        }

        if (invoice.Status != InvoiceStatus.Draft)
        {
            return ServiceResult<InvoiceDto>.Conflict("Only draft invoices can be finalized.");
        }

        if (invoice.Items.Count == 0)
        {
            return ServiceResult<InvoiceDto>.BadRequest("At least one invoice line is required to finalize.");
        }

        if (invoice.Customer is null || !invoice.Customer.IsActive)
        {
            return ServiceResult<InvoiceDto>.BadRequest("Customer must be active to finalize the invoice.");
        }

        var businessProfile = await _businessProfileRepository.GetAsync();
        if (businessProfile is null || string.IsNullOrWhiteSpace(businessProfile.StateCode))
        {
            return ServiceResult<InvoiceDto>.BadRequest(
                "Business profile StateCode must be configured before finalizing an invoice.");
        }

        var itemIds = invoice.Items.Select(x => x.ItemId).ToList();
        var items = await _itemRepository.GetByIdsForUpdateAsync(itemIds);
        var itemsById = items.ToDictionary(x => x.Id);

        foreach (var line in invoice.Items)
        {
            if (!itemsById.TryGetValue(line.ItemId, out var item) || !item.IsActive)
            {
                var label = item is not null ? $"'{item.Code} - {item.Name}'" : $"ID {line.ItemId}";
                return ServiceResult<InvoiceDto>.BadRequest($"Item {label} is inactive or missing and cannot be finalized.");
            }

            if (item.TaxRate is null)
            {
                return ServiceResult<InvoiceDto>.BadRequest($"Tax rate is missing for item '{item.Code} - {item.Name}'.");
            }
        }

        var shortItems = new List<string>();
        foreach (var line in invoice.Items)
        {
            var item = itemsById[line.ItemId];
            if (item.CurrentStock < line.Quantity)
            {
                shortItems.Add($"{item.Code} - {item.Name} (available: {item.CurrentStock}, required: {line.Quantity})");
            }
        }

        if (shortItems.Count > 0)
        {
            return ServiceResult<InvoiceDto>.Conflict(
                $"Insufficient stock for: {string.Join("; ", shortItems)}.");
        }

        var placeOfSupplyStateCode = invoice.Customer.StateCode.Trim();
        var isInterState = !string.Equals(
            placeOfSupplyStateCode,
            businessProfile.StateCode.Trim(),
            StringComparison.OrdinalIgnoreCase);

        var savedGrandTotal = invoice.GrandTotal;
        var priceOrTaxChanged = false;

        foreach (var line in invoice.Items)
        {
            var item = itemsById[line.ItemId];
            var savedTaxRate = line.TaxRatePercent;
            var savedCgst = line.Cgst;
            var savedSgst = line.Sgst;
            var savedIgst = line.Igst;

            line.TaxRatePercent = item.TaxRate!.RatePercent;
            CalculateLineGst(line, isInterState);

            if (line.TaxRatePercent != savedTaxRate
                || line.Cgst != savedCgst
                || line.Sgst != savedSgst
                || line.Igst != savedIgst)
            {
                priceOrTaxChanged = true;
            }
        }

        var subTotal = DocumentHelpers.RoundMoney(invoice.Items.Sum(x => x.LineSubTotal));
        var cgstTotal = DocumentHelpers.RoundMoney(invoice.Items.Sum(x => x.Cgst));
        var sgstTotal = DocumentHelpers.RoundMoney(invoice.Items.Sum(x => x.Sgst));
        var igstTotal = DocumentHelpers.RoundMoney(invoice.Items.Sum(x => x.Igst));
        var grandTotal = DocumentHelpers.RoundMoney(subTotal + cgstTotal + sgstTotal + igstTotal);

        if (priceOrTaxChanged || grandTotal != savedGrandTotal)
        {
            return ServiceResult<InvoiceDto>.Conflict(
                "Prices or tax rates changed since this draft was saved. Open the draft and save it again.");
        }

        var now = DateTime.UtcNow;
        var invoiceDateIst = DocumentHelpers.GetTodayIstDateAsUtc();
        var financialYear = DocumentHelpers.GetIndiaFinancialYear(invoiceDateIst);
        var sequenceNumber = await _documentCounterRepository.GetNextNumberAsync(InvoiceCounterName, financialYear);
        var invoiceNumber = $"INV-{financialYear}-{sequenceNumber:D4}";

        _invoiceRepository.SetOriginalRowVersion(invoice, expectedRowVersion);
        invoice.InvoiceNumber = invoiceNumber;
        invoice.InvoiceDate = invoiceDateIst;
        invoice.PlaceOfSupplyStateCode = placeOfSupplyStateCode;
        invoice.IsInterState = isInterState;
        invoice.SubTotal = subTotal;
        invoice.CgstTotal = cgstTotal;
        invoice.SgstTotal = sgstTotal;
        invoice.IgstTotal = igstTotal;
        invoice.GrandTotal = grandTotal;
        invoice.Status = InvoiceStatus.Finalized;
        invoice.PaymentStatus = InvoicePaymentStatus.Unpaid;
        invoice.FinalizedAtUtc = now;
        invoice.UpdatedAtUtc = now;

        var ledgerEntries = new List<StockLedger>();
        foreach (var line in invoice.Items)
        {
            var item = itemsById[line.ItemId];
            _itemRepository.SetOriginalRowVersion(item, item.RowVersion);
            item.CurrentStock -= line.Quantity;
            item.UpdatedAtUtc = now;

            ledgerEntries.Add(new StockLedger
            {
                ItemId = item.Id,
                MovementType = StockMovementType.SaleOut,
                QuantityChange = -line.Quantity,
                BalanceAfter = item.CurrentStock,
                ReferenceType = nameof(Invoice),
                ReferenceId = invoice.Id,
                CreatedByUserId = userId,
                CreatedAtUtc = now
            });
        }

        var priceOverrides = invoice.Items
            .Where(line => line.UnitPrice != itemsById[line.ItemId].SalePrice)
            .Select(line =>
            {
                var item = itemsById[line.ItemId];
                return $"{item.Code} (SalePrice: {item.SalePrice:F2}, Used: {line.UnitPrice:F2})";
            })
            .ToList();
        var overrideDetails = priceOverrides.Count > 0
            ? $" Price overrides: {string.Join("; ", priceOverrides)}."
            : string.Empty;

        _stockLedgerRepository.AddRange(ledgerEntries);
        _auditLogRepository.Add(new AuditLog
        {
            EntityName = nameof(Invoice),
            EntityId = invoice.Id,
            Action = "Finalize",
            UserId = userId,
            CreatedAtUtc = now,
            Details = $"Finalized invoice {invoiceNumber} (GrandTotal: {invoice.GrandTotal:F2}, IsInterState: {isInterState}).{overrideDetails}"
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

        var finalized = await _invoiceRepository.GetByIdAsync(invoice.Id);
        return ServiceResult<InvoiceDto>.Ok(MapToDto(finalized ?? invoice));
    }

    public async Task<ServiceResult<InvoiceDto>> CancelAsync(int id, CancelInvoiceDto request, string userId)
    {
        if (!DocumentHelpers.TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return ServiceResult<InvoiceDto>.BadRequest("A valid RowVersion is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return ServiceResult<InvoiceDto>.BadRequest("Cancel reason is required.");
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync();

        var invoice = await _invoiceRepository.GetByIdForUpdateAsync(id);
        if (invoice is null)
        {
            return ServiceResult<InvoiceDto>.NotFound($"Invoice {id} was not found.");
        }

        if (invoice.Status != InvoiceStatus.Finalized)
        {
            return ServiceResult<InvoiceDto>.Conflict("Only finalized invoices can be cancelled.");
        }

        if (invoice.PaidAmount > 0m)
        {
            return ServiceResult<InvoiceDto>.Conflict(
                "Cannot cancel an invoice that has received payments. Please reverse all payments first.");
        }

        var itemIds = invoice.Items.Select(x => x.ItemId).ToList();
        var items = await _itemRepository.GetByIdsForUpdateAsync(itemIds);
        var itemsById = items.ToDictionary(x => x.Id);

        var now = DateTime.UtcNow;
        var trimmedReason = request.Reason.Trim();

        _invoiceRepository.SetOriginalRowVersion(invoice, expectedRowVersion);
        invoice.Status = InvoiceStatus.Cancelled;
        invoice.CancelledAtUtc = now;
        invoice.CancelReason = trimmedReason;
        invoice.UpdatedAtUtc = now;

        var ledgerEntries = new List<StockLedger>();
        foreach (var line in invoice.Items)
        {
            if (!itemsById.TryGetValue(line.ItemId, out var item))
            {
                return ServiceResult<InvoiceDto>.Conflict($"Item ID {line.ItemId} is missing.");
            }

            _itemRepository.SetOriginalRowVersion(item, item.RowVersion);
            item.CurrentStock += line.Quantity;
            item.UpdatedAtUtc = now;

            ledgerEntries.Add(new StockLedger
            {
                ItemId = item.Id,
                MovementType = StockMovementType.SaleCancelIn,
                QuantityChange = line.Quantity,
                BalanceAfter = item.CurrentStock,
                ReferenceType = nameof(Invoice),
                ReferenceId = invoice.Id,
                CreatedByUserId = userId,
                CreatedAtUtc = now
            });
        }

        _stockLedgerRepository.AddRange(ledgerEntries);
        _auditLogRepository.Add(new AuditLog
        {
            EntityName = nameof(Invoice),
            EntityId = invoice.Id,
            Action = "Cancel",
            UserId = userId,
            CreatedAtUtc = now,
            Details = $"Cancelled invoice {invoice.InvoiceNumber}: {trimmedReason}"
        });

        try
        {
            await _unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (ConcurrencyConflictException ex)
        {
            await transaction.RollbackAsync();
            return ServiceResult<InvoiceDto>.Conflict(ex.Message);
        }

        var cancelled = await _invoiceRepository.GetByIdAsync(invoice.Id);
        return ServiceResult<InvoiceDto>.Ok(MapToDto(cancelled ?? invoice));
    }

    private async Task<ServiceResult<InvoiceDto>> ValidateIdempotentReplayAsync(
        Invoice existing,
        CreateInvoiceDto request)
    {
        const string mismatchMessage = "This idempotency key was already used with different data.";

        if (existing.CustomerId != request.CustomerId
            || request.Items is null
            || existing.Items.Count != request.Items.Count)
        {
            return ServiceResult<InvoiceDto>.Conflict(mismatchMessage);
        }

        var itemIds = request.Items.Select(x => x.ItemId).Distinct().ToList();
        if (itemIds.Count != request.Items.Count)
        {
            return ServiceResult<InvoiceDto>.Conflict(mismatchMessage);
        }

        var items = await _itemRepository.GetByIdsForUpdateAsync(itemIds);
        var itemsById = items.ToDictionary(x => x.Id);

        var existingLines = existing.Items
            .Select(x => (x.ItemId, x.Quantity, UnitPrice: DocumentHelpers.RoundMoney(x.UnitPrice)))
            .OrderBy(x => x.ItemId)
            .ToList();

        var incomingLines = new List<(int ItemId, int Quantity, decimal UnitPrice)>(request.Items.Count);
        foreach (var line in request.Items)
        {
            if (!itemsById.TryGetValue(line.ItemId, out var item))
            {
                return ServiceResult<InvoiceDto>.Conflict(mismatchMessage);
            }

            var resolvedPrice = DocumentHelpers.RoundMoney(line.UnitPrice ?? item.SalePrice);
            incomingLines.Add((line.ItemId, line.Quantity, resolvedPrice));
        }

        incomingLines.Sort((a, b) => a.ItemId.CompareTo(b.ItemId));

        for (var i = 0; i < existingLines.Count; i++)
        {
            if (existingLines[i] != incomingLines[i])
            {
                return ServiceResult<InvoiceDto>.Conflict(mismatchMessage);
            }
        }

        return ServiceResult<InvoiceDto>.Ok(MapToDto(existing));
    }

    private async Task<((List<InvoiceItem> Lines, string PlaceOfSupplyStateCode, bool IsInterState, decimal SubTotal, decimal CgstTotal, decimal SgstTotal, decimal IgstTotal, decimal GrandTotal) Result, string? Error)>
        ValidateAndBuildLinesAsync(int customerId, IReadOnlyList<SaveInvoiceItemDto> requestItems)
    {
        var customer = await _customerRepository.GetByIdAsync(customerId);
        if (customer is null || !customer.IsActive)
        {
            return (default, "Customer must exist and be active.");
        }

        if (requestItems is null || requestItems.Count == 0)
        {
            return (default, "At least one invoice line is required.");
        }

        var seenItemIds = new HashSet<int>();
        foreach (var line in requestItems)
        {
            if (line.Quantity <= 0)
            {
                return (default, "Line quantity must be greater than zero.");
            }

            if (line.UnitPrice.HasValue && line.UnitPrice.Value < 0m)
            {
                return (default, "Line unit price must be zero or greater.");
            }

            if (!seenItemIds.Add(line.ItemId))
            {
                return (default, "Duplicate items are not allowed in a single invoice.");
            }
        }

        var items = await _itemRepository.GetByIdsForUpdateAsync(seenItemIds);
        var itemsById = items.ToDictionary(x => x.Id);

        var businessProfile = await _businessProfileRepository.GetAsync();
        var placeOfSupplyStateCode = customer.StateCode.Trim();
        var isInterState = businessProfile is not null
            && !string.IsNullOrWhiteSpace(businessProfile.StateCode)
            && !string.Equals(placeOfSupplyStateCode, businessProfile.StateCode.Trim(), StringComparison.OrdinalIgnoreCase);

        var builtLines = new List<InvoiceItem>(requestItems.Count);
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

            var unitPrice = DocumentHelpers.RoundMoney(line.UnitPrice ?? item.SalePrice);
            var invoiceItem = new InvoiceItem
            {
                ItemId = item.Id,
                Quantity = line.Quantity,
                UnitPrice = unitPrice,
                TaxRatePercent = item.TaxRate.RatePercent
            };

            CalculateLineGst(invoiceItem, isInterState);
            builtLines.Add(invoiceItem);
        }

        var subTotal = DocumentHelpers.RoundMoney(builtLines.Sum(x => x.LineSubTotal));
        var cgstTotal = DocumentHelpers.RoundMoney(builtLines.Sum(x => x.Cgst));
        var sgstTotal = DocumentHelpers.RoundMoney(builtLines.Sum(x => x.Sgst));
        var igstTotal = DocumentHelpers.RoundMoney(builtLines.Sum(x => x.Igst));
        var grandTotal = DocumentHelpers.RoundMoney(subTotal + cgstTotal + sgstTotal + igstTotal);

        return ((builtLines, placeOfSupplyStateCode, isInterState, subTotal, cgstTotal, sgstTotal, igstTotal, grandTotal), null);
    }

    private static void CalculateLineGst(InvoiceItem line, bool isInterState)
    {
        line.LineSubTotal = DocumentHelpers.RoundMoney(line.Quantity * line.UnitPrice);

        if (isInterState)
        {
            line.Cgst = 0m;
            line.Sgst = 0m;
            line.Igst = DocumentHelpers.RoundMoney(line.LineSubTotal * line.TaxRatePercent / 100m);
        }
        else
        {
            var halfTax = DocumentHelpers.RoundMoney(line.LineSubTotal * line.TaxRatePercent / 200m);
            line.Cgst = halfTax;
            line.Sgst = halfTax;
            line.Igst = 0m;
        }

        line.LineTotal = DocumentHelpers.RoundMoney(line.LineSubTotal + line.Cgst + line.Sgst + line.Igst);
    }

    private static PagedResultDto<InvoiceListItemDto> EmptyPage(int page, int pageSize) => new()
    {
        Items = [],
        TotalCount = 0,
        Page = page,
        PageSize = pageSize
    };

    private static InvoiceListItemDto MapToListItemDto(Invoice invoice) => new()
    {
        Id = invoice.Id,
        InvoiceNumber = invoice.InvoiceNumber,
        CustomerId = invoice.CustomerId,
        CustomerName = invoice.Customer?.Name ?? string.Empty,
        InvoiceDate = invoice.InvoiceDate,
        PlaceOfSupplyStateCode = invoice.PlaceOfSupplyStateCode,
        IsInterState = invoice.IsInterState,
        Status = invoice.Status.ToString(),
        PaymentStatus = invoice.PaymentStatus.ToString(),
        SubTotal = invoice.SubTotal,
        CgstTotal = invoice.CgstTotal,
        SgstTotal = invoice.SgstTotal,
        IgstTotal = invoice.IgstTotal,
        GrandTotal = invoice.GrandTotal,
        PaidAmount = invoice.PaidAmount,
        CreatedAtUtc = invoice.CreatedAtUtc,
        UpdatedAtUtc = invoice.UpdatedAtUtc,
        RowVersion = Convert.ToBase64String(invoice.RowVersion)
    };

    private static InvoiceDto MapToDto(Invoice invoice) => new()
    {
        Id = invoice.Id,
        InvoiceNumber = invoice.InvoiceNumber,
        CustomerId = invoice.CustomerId,
        CustomerName = invoice.Customer?.Name ?? string.Empty,
        InvoiceDate = invoice.InvoiceDate,
        PlaceOfSupplyStateCode = invoice.PlaceOfSupplyStateCode,
        IsInterState = invoice.IsInterState,
        Status = invoice.Status.ToString(),
        PaymentStatus = invoice.PaymentStatus.ToString(),
        SubTotal = invoice.SubTotal,
        CgstTotal = invoice.CgstTotal,
        SgstTotal = invoice.SgstTotal,
        IgstTotal = invoice.IgstTotal,
        GrandTotal = invoice.GrandTotal,
        PaidAmount = invoice.PaidAmount,
        IdempotencyKey = invoice.IdempotencyKey,
        Notes = invoice.Notes,
        FinalizedAtUtc = invoice.FinalizedAtUtc,
        CancelledAtUtc = invoice.CancelledAtUtc,
        CancelReason = invoice.CancelReason,
        CreatedAtUtc = invoice.CreatedAtUtc,
        UpdatedAtUtc = invoice.UpdatedAtUtc,
        RowVersion = Convert.ToBase64String(invoice.RowVersion),
        Items = invoice.Items
            .OrderBy(x => x.Id)
            .Select(x => new InvoiceItemDto
            {
                Id = x.Id,
                ItemId = x.ItemId,
                ItemCode = x.Item?.Code ?? string.Empty,
                ItemName = x.Item?.Name ?? string.Empty,
                HsnCode = x.Item?.HsnCode,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                TaxRatePercent = x.TaxRatePercent,
                LineSubTotal = x.LineSubTotal,
                Cgst = x.Cgst,
                Sgst = x.Sgst,
                Igst = x.Igst,
                LineTotal = x.LineTotal
            })
            .ToList()
    };
}
