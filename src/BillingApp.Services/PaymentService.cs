using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Invoices;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

public class PaymentService : IPaymentService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IUnitOfWork _unitOfWork;

    public PaymentService(
        IPaymentRepository paymentRepository,
        IInvoiceRepository invoiceRepository,
        IAuditLogRepository auditLogRepository,
        IUnitOfWork unitOfWork)
    {
        _paymentRepository = paymentRepository;
        _invoiceRepository = invoiceRepository;
        _auditLogRepository = auditLogRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<ServiceResult<IReadOnlyList<PaymentDto>>> GetByInvoiceIdAsync(int invoiceId)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(invoiceId);
        if (invoice is null)
        {
            return ServiceResult<IReadOnlyList<PaymentDto>>.NotFound($"Invoice {invoiceId} was not found.");
        }

        var payments = await _paymentRepository.GetByInvoiceIdAsync(invoiceId);
        return ServiceResult<IReadOnlyList<PaymentDto>>.Ok(payments.Select(MapToDto).ToList());
    }

    public async Task<ServiceResult<PaymentDto>> AddPaymentAsync(int invoiceId, CreatePaymentDto request, string userId)
    {
        var amount = DocumentHelpers.RoundMoney(request.Amount);
        if (amount <= 0m)
        {
            return ServiceResult<PaymentDto>.BadRequest("Payment amount must be greater than zero.");
        }

        if (!Enum.TryParse<PaymentMethod>(request.Method?.Trim(), ignoreCase: true, out var method))
        {
            return ServiceResult<PaymentDto>.BadRequest("Payment method must be Cash, Upi, Card, or BankTransfer.");
        }

        if (!DocumentHelpers.TryDecodeRowVersion(request.InvoiceRowVersion, out var expectedInvoiceRowVersion))
        {
            return ServiceResult<PaymentDto>.BadRequest("A valid InvoiceRowVersion is required.");
        }

        var normalizedPaymentDate = DocumentHelpers.NormalizeUtc(request.PaymentDate);
        if (DocumentHelpers.ToIndiaDate(normalizedPaymentDate) > DocumentHelpers.GetTodayIstDate())
        {
            return ServiceResult<PaymentDto>.BadRequest("PaymentDate cannot be later than today (India Standard Time).");
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync();

        var invoice = await _invoiceRepository.GetByIdForUpdateAsync(invoiceId);
        if (invoice is null)
        {
            return ServiceResult<PaymentDto>.NotFound($"Invoice {invoiceId} was not found.");
        }

        if (invoice.Status != InvoiceStatus.Finalized)
        {
            return ServiceResult<PaymentDto>.Conflict("Payments can only be recorded on finalized invoices.");
        }

        var amountDue = DocumentHelpers.RoundMoney(invoice.GrandTotal - invoice.PaidAmount);
        if (amount > amountDue)
        {
            return ServiceResult<PaymentDto>.Conflict(
                $"Payment amount ({amount:F2}) exceeds the amount due ({amountDue:F2}).");
        }

        var now = DateTime.UtcNow;
        _invoiceRepository.SetOriginalRowVersion(invoice, expectedInvoiceRowVersion);

        invoice.PaidAmount = DocumentHelpers.RoundMoney(invoice.PaidAmount + amount);
        invoice.PaymentStatus = ComputePaymentStatus(invoice.PaidAmount, invoice.GrandTotal);
        invoice.UpdatedAtUtc = now;

        var payment = new Payment
        {
            InvoiceId = invoice.Id,
            Amount = amount,
            Method = method,
            ReferenceNumber = DocumentHelpers.TrimOrNull(request.ReferenceNumber),
            PaymentDate = normalizedPaymentDate,
            Status = PaymentRecordStatus.Received,
            CreatedByUserId = userId,
            CreatedAtUtc = now
        };

        _paymentRepository.Add(payment);
        _auditLogRepository.Add(new AuditLog
        {
            EntityName = nameof(Invoice),
            EntityId = invoice.Id,
            Action = "AddPayment",
            UserId = userId,
            CreatedAtUtc = now,
            Details = $"Recorded {method} payment of {amount:F2} on invoice {invoice.InvoiceNumber}. PaidAmount: {invoice.PaidAmount:F2}/{invoice.GrandTotal:F2}."
        });

        try
        {
            await _unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (ConcurrencyConflictException ex)
        {
            await transaction.RollbackAsync();
            return ServiceResult<PaymentDto>.Conflict(ex.Message);
        }

        return ServiceResult<PaymentDto>.Created(MapToDto(payment));
    }

    public async Task<ServiceResult<PaymentDto>> ReversePaymentAsync(
        int invoiceId,
        int paymentId,
        ReversePaymentDto request,
        string userId)
    {
        if (!DocumentHelpers.TryDecodeRowVersion(request.RowVersion, out var expectedRowVersion))
        {
            return ServiceResult<PaymentDto>.BadRequest("A valid RowVersion is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return ServiceResult<PaymentDto>.BadRequest("Reverse reason is required.");
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync();

        var invoice = await _invoiceRepository.GetByIdForUpdateAsync(invoiceId);
        if (invoice is null)
        {
            return ServiceResult<PaymentDto>.NotFound($"Invoice {invoiceId} was not found.");
        }

        var payment = await _paymentRepository.GetByIdForUpdateAsync(paymentId);
        if (payment is null || payment.InvoiceId != invoiceId)
        {
            return ServiceResult<PaymentDto>.NotFound($"Payment {paymentId} was not found on invoice {invoiceId}.");
        }

        if (payment.Status != PaymentRecordStatus.Received)
        {
            return ServiceResult<PaymentDto>.Conflict("Only received payments can be reversed.");
        }

        var now = DateTime.UtcNow;
        var trimmedReason = request.Reason.Trim();

        _paymentRepository.SetOriginalRowVersion(payment, expectedRowVersion);
        _invoiceRepository.SetOriginalRowVersion(invoice, invoice.RowVersion);

        payment.Status = PaymentRecordStatus.Reversed;
        payment.ReversedAtUtc = now;
        payment.ReverseReason = trimmedReason;

        invoice.PaidAmount = DocumentHelpers.RoundMoney(Math.Max(0m, invoice.PaidAmount - payment.Amount));
        invoice.PaymentStatus = ComputePaymentStatus(invoice.PaidAmount, invoice.GrandTotal);
        invoice.UpdatedAtUtc = now;

        _auditLogRepository.Add(new AuditLog
        {
            EntityName = nameof(Payment),
            EntityId = payment.Id,
            Action = "Reverse",
            UserId = userId,
            CreatedAtUtc = now,
            Details = $"Reversed payment #{payment.Id} ({payment.Amount:F2}) on invoice {invoice.InvoiceNumber}: {trimmedReason}"
        });

        try
        {
            await _unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (ConcurrencyConflictException ex)
        {
            await transaction.RollbackAsync();
            return ServiceResult<PaymentDto>.Conflict(ex.Message);
        }

        return ServiceResult<PaymentDto>.Ok(MapToDto(payment));
    }

    private static InvoicePaymentStatus ComputePaymentStatus(decimal paidAmount, decimal grandTotal)
    {
        if (paidAmount <= 0m)
        {
            return InvoicePaymentStatus.Unpaid;
        }

        return paidAmount >= grandTotal
            ? InvoicePaymentStatus.Paid
            : InvoicePaymentStatus.PartiallyPaid;
    }

    private static PaymentDto MapToDto(Payment payment) => new()
    {
        Id = payment.Id,
        InvoiceId = payment.InvoiceId,
        Amount = payment.Amount,
        Method = payment.Method.ToString(),
        ReferenceNumber = payment.ReferenceNumber,
        PaymentDate = payment.PaymentDate,
        Status = payment.Status.ToString(),
        ReversedAtUtc = payment.ReversedAtUtc,
        ReverseReason = payment.ReverseReason,
        CreatedByUserId = payment.CreatedByUserId,
        CreatedAtUtc = payment.CreatedAtUtc,
        RowVersion = Convert.ToBase64String(payment.RowVersion)
    };
}
