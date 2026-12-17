using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SuperX.Application.Abstractions;
using SuperX.Domain.Billing;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.Documents;

/// <summary>
/// Draws invoices and credit notes with QuestPDF. Both use one layout: the shop and the document
/// number at the top, the client's address, the lines, the totals and a closing note.
/// </summary>
public sealed class QuestPdfRenderer : IPdfRenderer
{
    // The seller's details. A real shop would read them from its settings.
    private static readonly string[] Seller = ["SuperX d.o.o.", "Bulevar 1", "11000 Belgrade, Serbia", "VAT RS100000001"];
    private const string BankAccount = "RS35 1050 0812 3123 1231 73";

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public QuestPdfRenderer()
    {
        // Free for individuals and small companies: https://www.questpdf.com/license/
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] RenderInvoice(Invoice invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);

        var details = new List<(string, string)>
        {
            ("Date", Date(invoice.IssuedAt)),
            ("Order", invoice.OrderNumber),
            ("Due date", invoice.DueDate.ToString("yyyy-MM-dd", Culture)),
            ("Status", Status(invoice.Status)),
        };

        // After the totals: what happened since the invoice was issued, if anything.
        var settlement = new List<(string, Money)>();
        if (invoice.CreditedAmount.IsPositive)
        {
            settlement.Add(("Credited", -invoice.CreditedAmount));
        }

        if (!invoice.PaidAmount.IsZero)
        {
            settlement.Add(("Paid", -invoice.PaidAmount));
        }

        if (settlement.Count > 0)
        {
            settlement.Add(invoice.RefundDue.IsPositive ? ("Refund due", invoice.RefundDue) : ("Amount due", invoice.AmountDue));
        }

        var note = invoice.PaymentMethod == PaymentMethod.Card ? "Paid by card: the total is charged to the card you shopped with."
            : invoice.AmountDue.IsZero ? "Nothing is left to pay on this invoice."
            : $"Please transfer {invoice.AmountDue} to {BankAccount} by {invoice.DueDate:yyyy-MM-dd}, quoting {invoice.Number}.";

        return Render(new Sheet("Invoice", invoice.Number, details, invoice.ClientName, invoice.BillingAddress, invoice.Lines, invoice.Totals, settlement, note));
    }

    public byte[] RenderCreditNote(CreditNote creditNote, Invoice invoice)
    {
        ArgumentNullException.ThrowIfNull(creditNote);
        ArgumentNullException.ThrowIfNull(invoice);

        var details = new List<(string, string)>
        {
            ("Date", Date(creditNote.IssuedAt)),
            ("Invoice", creditNote.InvoiceNumber),
            ("Reason", creditNote.Reason),
        };

        var note = invoice.PaymentMethod == PaymentMethod.Card
            ? "Anything already paid for these lines is refunded to your card."
            : $"The credited amount is deducted from invoice {invoice.Number}.";

        return Render(new Sheet("Credit note", creditNote.Number, details, invoice.ClientName, invoice.BillingAddress, creditNote.Lines, creditNote.Totals, [], note));
    }

    private static byte[] Render(Sheet sheet) =>
        Document
            .Create(document => document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(text => text.FontSize(10));

                page.Header().Element(header => Header(header, sheet));
                page.Content().PaddingVertical(24).Element(content => Content(content, sheet));
                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(8).FontColor(Colors.Grey.Medium));
                    text.Span($"{sheet.Title} {sheet.Number} · page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });
            }))
            .WithMetadata(new DocumentMetadata { Title = $"{sheet.Title} {sheet.Number}", Author = Seller[0] })
            .GeneratePdf();

    private static void Header(IContainer container, Sheet sheet) =>
        container.Row(row =>
        {
            row.RelativeItem().Column(seller =>
            {
                seller.Item().Text("SuperX").FontSize(20).Bold().FontColor(Colors.Blue.Darken2);
                foreach (var line in Seller)
                {
                    seller.Item().Text(line).FontColor(Colors.Grey.Darken1);
                }
            });

            row.RelativeItem().AlignRight().Column(document =>
            {
                document.Item().AlignRight().Text(sheet.Title.ToUpperInvariant()).FontSize(16).Bold();
                document.Item().AlignRight().Text(sheet.Number).FontSize(12);
                foreach (var (label, value) in sheet.Details)
                {
                    document.Item().AlignRight().Text(text =>
                    {
                        text.Span($"{label}: ").FontColor(Colors.Grey.Darken1);
                        text.Span(value);
                    });
                }
            });
        });

    private static void Content(IContainer container, Sheet sheet) =>
        container.Column(column =>
        {
            column.Spacing(16);

            column.Item().Column(client =>
            {
                client.Item().Text("Bill to").FontColor(Colors.Grey.Darken1);
                client.Item().Text(sheet.ClientName).Bold();
                client.Item().Text(sheet.Address.Street);
                client.Item().Text($"{sheet.Address.PostalCode} {sheet.Address.City}, {sheet.Address.Country}");
            });

            column.Item().Element(lines => Lines(lines, sheet.Lines));
            column.Item().AlignRight().Width(220).Element(totals => Totals(totals, sheet));
            column.Item().Text(sheet.Note).Italic();
        });

    private static void Lines(IContainer container, IEnumerable<DocumentLine> lines) =>
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(90);
                columns.RelativeColumn();
                columns.ConstantColumn(35);
                columns.ConstantColumn(70);
                columns.ConstantColumn(40);
                columns.ConstantColumn(75);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderCell).Text("SKU");
                header.Cell().Element(HeaderCell).Text("Article");
                header.Cell().Element(HeaderCell).AlignRight().Text("Qty");
                header.Cell().Element(HeaderCell).AlignRight().Text("Unit price");
                header.Cell().Element(HeaderCell).AlignRight().Text("VAT");
                header.Cell().Element(HeaderCell).AlignRight().Text("Net");
            });

            foreach (var line in lines)
            {
                table.Cell().Element(Cell).Text(line.Sku);
                table.Cell().Element(Cell).Text(line.Name);
                table.Cell().Element(Cell).AlignRight().Text(line.Quantity.ToString(Culture));
                table.Cell().Element(Cell).AlignRight().Text(line.UnitPrice.ToString());
                table.Cell().Element(Cell).AlignRight().Text(line.VatRate.ToString());
                table.Cell().Element(Cell).AlignRight().Text(line.Net.ToString());
            }
        });

    private static void Totals(IContainer container, Sheet sheet) =>
        container.Column(column =>
        {
            column.Item().Element(row => Amount(row, "Net", sheet.Totals.Net));
            column.Item().Element(row => Amount(row, "VAT", sheet.Totals.Vat));
            column.Item().BorderTop(1).PaddingTop(4).Element(row => Amount(row, "Total", sheet.Totals.Gross, bold: true));
            foreach (var (label, value) in sheet.Settlement)
            {
                column.Item().Element(row => Amount(row, label, value));
            }
        });

    private static void Amount(IContainer container, string label, Money amount, bool bold = false) =>
        container.PaddingVertical(2).Row(row =>
        {
            var name = row.RelativeItem().Text(label);
            var value = row.RelativeItem().AlignRight().Text(amount.ToString());
            if (bold)
            {
                name.Bold();
                value.Bold();
            }
        });

    private static IContainer HeaderCell(IContainer container) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Darken1).PaddingVertical(4).DefaultTextStyle(text => text.SemiBold());

    private static IContainer Cell(IContainer container) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten2).PaddingVertical(4);

    private static string Date(DateTimeOffset value) => value.ToString("yyyy-MM-dd", Culture);

    private static string Status(InvoiceStatus status) => status switch
    {
        InvoiceStatus.PartiallyPaid => "Partially paid",
        _ => status.ToString(),
    };

    /// <summary>What a page shows, whichever document it is.</summary>
    private sealed record Sheet(
        string Title,
        string Number,
        IReadOnlyList<(string Label, string Value)> Details,
        string ClientName,
        Address Address,
        IEnumerable<DocumentLine> Lines,
        DocumentTotals Totals,
        IReadOnlyList<(string Label, Money Value)> Settlement,
        string Note);
}
