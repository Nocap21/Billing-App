using System.Globalization;
using System.Text.RegularExpressions;
using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Exports;
using BillingApp.Core.Entities;
using BillingApp.Core.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace BillingApp.Services;

public partial class InvoicePdfService : IInvoicePdfService
{
    private static readonly CultureInfo IndianCulture = CultureInfo.GetCultureInfo("en-IN");

    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IBusinessProfileRepository _businessProfileRepository;
    private readonly IPaymentRepository _paymentRepository;

    public InvoicePdfService(
        IInvoiceRepository invoiceRepository,
        IBusinessProfileRepository businessProfileRepository,
        IPaymentRepository paymentRepository)
    {
        _invoiceRepository = invoiceRepository;
        _businessProfileRepository = businessProfileRepository;
        _paymentRepository = paymentRepository;
    }

    public async Task<ServiceResult<ExportFileResult>> GenerateInvoicePdfAsync(int invoiceId)
    {
        var invoice = await _invoiceRepository.GetByIdAsync(invoiceId);
        if (invoice is null)
        {
            return ServiceResult<ExportFileResult>.NotFound($"Invoice {invoiceId} was not found.");
        }

        if (invoice.Status == InvoiceStatus.Draft)
        {
            return ServiceResult<ExportFileResult>.Conflict(
                "Draft invoices cannot be exported as PDF. Finalize the invoice first.");
        }

        var businessProfile = await _businessProfileRepository.GetAsync();
        var payments = await _paymentRepository.GetByInvoiceIdAsync(invoiceId);
        var receivedPayments = payments
            .Where(p => p.Status == PaymentRecordStatus.Received)
            .OrderBy(p => p.PaymentDate)
            .ThenBy(p => p.Id)
            .ToList();

        var pdfBytes = BuildPdf(invoice, businessProfile, receivedPayments);
        var safeInvoiceNumber = SanitizeFileName(invoice.InvoiceNumber ?? $"INV-{invoice.Id}");

        return ServiceResult<ExportFileResult>.Ok(new ExportFileResult
        {
            Content = pdfBytes,
            ContentType = "application/pdf",
            FileName = $"{safeInvoiceNumber}.pdf"
        });
    }

    private static byte[] BuildPdf(
        Invoice invoice,
        BusinessProfile? businessProfile,
        IReadOnlyList<Payment> receivedPayments)
    {
        var invoiceDateIst = DocumentHelpers.ToIndiaDate(invoice.InvoiceDate);
        var orderedItems = invoice.Items.OrderBy(x => x.Id).ToList();

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9).FontColor(Colors.Grey.Darken4));

                page.Header().Element(c => ComposeHeader(c, invoice, businessProfile));
                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    if (invoice.Status == InvoiceStatus.Cancelled)
                    {
                        col.Item().Element(c => ComposeCancelledBanner(c, invoice.CancelReason));
                    }

                    col.Item().Element(c => ComposeInvoiceAndCustomerMeta(c, invoice, invoiceDateIst));
                    col.Item().Element(c => ComposeItemsTable(c, invoice, orderedItems));
                    col.Item().Element(c => ComposeTotals(c, invoice));
                    col.Item().Element(c => ComposePaymentsSummary(c, invoice, receivedPayments));

                    if (!string.IsNullOrWhiteSpace(invoice.Notes))
                    {
                        col.Item().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(notesCol =>
                        {
                            notesCol.Item().Text("Notes").SemiBold().FontSize(8.5f);
                            notesCol.Item().Text(invoice.Notes.Trim()).FontSize(8.5f);
                        });
                    }
                });
                page.Footer().Element(ComposeFooter);
            });
        });

        return document.GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, Invoice invoice, BusinessProfile? profile)
    {
        container.BorderBottom(1).BorderColor(Colors.Grey.Medium).PaddingBottom(8).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(profile?.Name ?? "Business Profile Not Configured")
                    .FontSize(14).Bold().FontColor(Colors.Black);

                if (!string.IsNullOrWhiteSpace(profile?.Address))
                {
                    col.Item().Text(profile.Address.Trim()).FontSize(8.5f);
                }

                var gstinText = string.IsNullOrWhiteSpace(profile?.Gstin) ? "N/A" : profile.Gstin.Trim();
                var stateText = string.IsNullOrWhiteSpace(profile?.StateCode) ? "N/A" : profile.StateCode.Trim();
                col.Item().Text($"GSTIN: {gstinText}  |  State Code: {stateText}").FontSize(8.5f);
            });

            row.ConstantItem(160).AlignRight().Column(col =>
            {
                col.Item().AlignRight().Text("TAX INVOICE").FontSize(16).Bold().FontColor(Colors.Blue.Darken3);
                if (invoice.Status == InvoiceStatus.Cancelled)
                {
                    col.Item().AlignRight().Text("CANCELLED").FontSize(11).Bold().FontColor(Colors.Red.Darken2);
                }
            });
        });
    }

    private static void ComposeCancelledBanner(IContainer container, string? cancelReason)
    {
        container.Background(Colors.Red.Lighten5)
            .Border(1)
            .BorderColor(Colors.Red.Medium)
            .Padding(8)
            .Column(col =>
            {
                col.Item().Text("CANCELLED INVOICE").Bold().FontSize(10).FontColor(Colors.Red.Darken2);
                if (!string.IsNullOrWhiteSpace(cancelReason))
                {
                    col.Item().Text($"Reason: {cancelReason.Trim()}").FontSize(8.5f).FontColor(Colors.Red.Darken3);
                }
            });
    }

    private static void ComposeInvoiceAndCustomerMeta(IContainer container, Invoice invoice, DateTime invoiceDateIst)
    {
        var customer = invoice.Customer;

        container.Row(row =>
        {
            row.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(col =>
            {
                col.Spacing(2);
                col.Item().Text("Bill To").SemiBold().FontSize(9).FontColor(Colors.Grey.Darken2);
                col.Item().Text(customer?.Name ?? "Unknown Customer").Bold().FontSize(10);

                if (!string.IsNullOrWhiteSpace(customer?.Address))
                {
                    col.Item().Text(customer.Address.Trim()).FontSize(8.5f);
                }

                if (!string.IsNullOrWhiteSpace(customer?.Gstin))
                {
                    col.Item().Text($"GSTIN: {customer.Gstin.Trim()}").FontSize(8.5f);
                }

                var customerState = string.IsNullOrWhiteSpace(customer?.StateCode) ? "N/A" : customer.StateCode.Trim();
                col.Item().Text($"State Code: {customerState}").FontSize(8.5f);
            });

            row.ConstantItem(12);

            row.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(col =>
            {
                col.Spacing(2);
                col.Item().Text("Invoice Details").SemiBold().FontSize(9).FontColor(Colors.Grey.Darken2);
                col.Item().Text($"Invoice Number: {invoice.InvoiceNumber ?? $"DRAFT-{invoice.Id}"}").Bold();
                col.Item().Text($"Invoice Date (IST): {invoiceDateIst:dd-MMM-yyyy}");
                col.Item().Text($"Place of Supply (State Code): {invoice.PlaceOfSupplyStateCode}");
                col.Item().Text($"Supply Type: {(invoice.IsInterState ? "Inter-State (IGST)" : "Intra-State (CGST + SGST)")}");
            });
        });
    }

    private static void ComposeItemsTable(
        IContainer container,
        Invoice invoice,
        IReadOnlyList<InvoiceItem> items)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(24);   // #
                columns.RelativeColumn(2.4f); // Item
                columns.ConstantColumn(52);   // HSN
                columns.ConstantColumn(34);   // Qty
                columns.ConstantColumn(56);   // Rate
                columns.ConstantColumn(62);   // Taxable
                columns.ConstantColumn(38);   // Tax %
                if (invoice.IsInterState)
                {
                    columns.ConstantColumn(64); // IGST
                }
                else
                {
                    columns.ConstantColumn(54); // CGST
                    columns.ConstantColumn(54); // SGST
                }
                columns.ConstantColumn(66);   // Line Total
            });

            table.Header(header =>
            {
                HeaderCell(header.Cell(), "#");
                HeaderCell(header.Cell(), "Item");
                HeaderCell(header.Cell(), "HSN");
                HeaderCell(header.Cell(), "Qty", alignRight: true);
                HeaderCell(header.Cell(), "Rate", alignRight: true);
                HeaderCell(header.Cell(), "Taxable", alignRight: true);
                HeaderCell(header.Cell(), "Tax %", alignRight: true);
                if (invoice.IsInterState)
                {
                    HeaderCell(header.Cell(), "IGST", alignRight: true);
                }
                else
                {
                    HeaderCell(header.Cell(), "CGST", alignRight: true);
                    HeaderCell(header.Cell(), "SGST", alignRight: true);
                }
                HeaderCell(header.Cell(), "Total", alignRight: true);
            });

            for (var index = 0; index < items.Count; index++)
            {
                var line = items[index];
                var itemName = line.Item?.Name ?? $"Item #{line.ItemId}";
                var hsn = string.IsNullOrWhiteSpace(line.Item?.HsnCode) ? "-" : line.Item.HsnCode.Trim();

                BodyCell(table.Cell(), (index + 1).ToString(CultureInfo.InvariantCulture));
                BodyCell(table.Cell(), itemName);
                BodyCell(table.Cell(), hsn);
                BodyCell(table.Cell(), line.Quantity.ToString(CultureInfo.InvariantCulture), alignRight: true);
                BodyCell(table.Cell(), FormatMoney(line.UnitPrice), alignRight: true);
                BodyCell(table.Cell(), FormatMoney(line.LineSubTotal), alignRight: true);
                BodyCell(table.Cell(), $"{line.TaxRatePercent:0.##}%", alignRight: true);
                if (invoice.IsInterState)
                {
                    BodyCell(table.Cell(), FormatMoney(line.Igst), alignRight: true);
                }
                else
                {
                    BodyCell(table.Cell(), FormatMoney(line.Cgst), alignRight: true);
                    BodyCell(table.Cell(), FormatMoney(line.Sgst), alignRight: true);
                }
                BodyCell(table.Cell(), FormatMoney(line.LineTotal), alignRight: true);
            }
        });
    }

    private static void ComposeTotals(IContainer container, Invoice invoice)
    {
        string amountInWords;
        try
        {
            amountInWords = IndianAmountInWords.Convert(invoice.GrandTotal);
        }
        catch (ArgumentOutOfRangeException)
        {
            amountInWords = "Amount in words not available";
        }

        container.Row(row =>
        {
            row.RelativeItem().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(col =>
            {
                col.Item().Text("Amount in Words").SemiBold().FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                col.Item().PaddingTop(2).Text(amountInWords).SemiBold().FontSize(9);
            });

            row.ConstantItem(12);

            row.ConstantItem(220).Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(col =>
            {
                col.Spacing(3);
                TotalRow(col, "Subtotal", FormatMoney(invoice.SubTotal));
                if (invoice.IsInterState)
                {
                    TotalRow(col, "IGST", FormatMoney(invoice.IgstTotal));
                }
                else
                {
                    TotalRow(col, "CGST", FormatMoney(invoice.CgstTotal));
                    TotalRow(col, "SGST", FormatMoney(invoice.SgstTotal));
                }
                col.Item().BorderTop(0.75f).BorderColor(Colors.Grey.Medium).PaddingTop(4).Row(totalRow =>
                {
                    totalRow.RelativeItem().Text("Grand Total").Bold().FontSize(10);
                    totalRow.AutoItem().Text(FormatMoney(invoice.GrandTotal)).Bold().FontSize(10);
                });
            });
        });
    }

    private static void ComposePaymentsSummary(
        IContainer container,
        Invoice invoice,
        IReadOnlyList<Payment> receivedPayments)
    {
        var amountDueText = invoice.Status == InvoiceStatus.Cancelled
            ? "Amount Due: Rs. 0.00 (cancelled)"
            : $"Amount Due: {FormatMoney(invoice.GrandTotal - invoice.PaidAmount)}";

        container.Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(col =>
        {
            col.Spacing(6);
            col.Item().Text("Payments Summary").SemiBold().FontSize(9.5f);

            if (receivedPayments.Count == 0)
            {
                col.Item().Text("No received payments recorded.").FontSize(8.5f).FontColor(Colors.Grey.Darken1);
            }
            else
            {
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(85);
                        columns.ConstantColumn(90);
                        columns.RelativeColumn();
                        columns.ConstantColumn(95);
                    });

                    table.Header(header =>
                    {
                        HeaderCell(header.Cell(), "Date (IST)");
                        HeaderCell(header.Cell(), "Method");
                        HeaderCell(header.Cell(), "Reference");
                        HeaderCell(header.Cell(), "Amount", alignRight: true);
                    });

                    foreach (var payment in receivedPayments)
                    {
                        var paymentDateIst = DocumentHelpers.ToIndiaDate(payment.PaymentDate);
                        BodyCell(table.Cell(), $"{paymentDateIst:dd-MMM-yyyy}");
                        BodyCell(table.Cell(), payment.Method.ToString());
                        BodyCell(table.Cell(), string.IsNullOrWhiteSpace(payment.ReferenceNumber) ? "-" : payment.ReferenceNumber.Trim());
                        BodyCell(table.Cell(), FormatMoney(payment.Amount), alignRight: true);
                    }
                });
            }

            col.Item().Row(summaryRow =>
            {
                summaryRow.RelativeItem().Text($"Amount Paid: {FormatMoney(invoice.PaidAmount)}").SemiBold();
                summaryRow.RelativeItem().AlignRight().Text(amountDueText).Bold();
            });
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container.BorderTop(0.5f).BorderColor(Colors.Grey.Lighten2).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text("This is a computer-generated invoice.").FontSize(8).FontColor(Colors.Grey.Darken1);
            row.AutoItem().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken1));
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        });
    }

    private static void HeaderCell(IContainer cell, string text, bool alignRight = false)
    {
        var styled = cell
            .Background(Colors.Grey.Lighten3)
            .BorderBottom(0.75f)
            .BorderColor(Colors.Grey.Medium)
            .PaddingVertical(4)
            .PaddingHorizontal(4);

        if (alignRight)
        {
            styled.AlignRight().Text(text).SemiBold().FontSize(8);
        }
        else
        {
            styled.Text(text).SemiBold().FontSize(8);
        }
    }

    private static void BodyCell(IContainer cell, string text, bool alignRight = false)
    {
        var styled = cell
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten3)
            .PaddingVertical(3.5f)
            .PaddingHorizontal(4);

        if (alignRight)
        {
            styled.AlignRight().Text(text).FontSize(8);
        }
        else
        {
            styled.Text(text).FontSize(8);
        }
    }

    private static void TotalRow(ColumnDescriptor col, string label, string value)
    {
        col.Item().Row(row =>
        {
            row.RelativeItem().Text(label).FontSize(8.5f);
            row.AutoItem().Text(value).FontSize(8.5f);
        });
    }

    // QuestPDF's default bundled Lato font does not reliably include the U+20B9 Rupee glyph, so we use "Rs."
    private static string FormatMoney(decimal value)
        => $"Rs. {value.ToString("N2", IndianCulture)}";

    private static string SanitizeFileName(string value)
    {
        var cleaned = UnsafeFileNameCharsRegex().Replace(value.Trim(), "_");
        return string.IsNullOrWhiteSpace(cleaned) ? "invoice" : cleaned;
    }

    [GeneratedRegex(@"[^A-Za-z0-9\-_]")]
    private static partial Regex UnsafeFileNameCharsRegex();
}
