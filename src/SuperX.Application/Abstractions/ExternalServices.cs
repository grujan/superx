using SuperX.Domain.Billing;
using SuperX.Domain.Common;

namespace SuperX.Application.Abstractions;

/// <summary>A card payment provider (Stripe, Adyen, ...). The demo uses a fake one.</summary>
public interface IPaymentGateway
{
    Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken ct = default);

    Task<PaymentResult> RefundAsync(PaymentRequest request, CancellationToken ct = default);
}

public sealed record PaymentRequest(Guid ClientId, string Reference, Money Amount);

public sealed record PaymentResult(bool Succeeded, string? TransactionId, string? Error)
{
    public static PaymentResult Success(string transactionId) => new(true, transactionId, null);

    public static PaymentResult Failure(string error) => new(false, null, error);
}

/// <summary>Sends messages to clients or staff: by email, or to the log when no mail server is set up.</summary>
public interface INotificationSender
{
    Task SendAsync(Notification notification, CancellationToken ct = default);
}

public sealed record Notification(string To, string Subject, string Body)
{
    public IReadOnlyList<DocumentFile> Attachments { get; init; } = [];
}

/// <summary>A generated file: a download, or an email attachment.</summary>
public sealed record DocumentFile(string FileName, string ContentType, byte[] Content);

/// <summary>Draws invoices and credit notes as PDF files.</summary>
public interface IPdfRenderer
{
    byte[] RenderInvoice(Invoice invoice);

    /// <summary>The credit note, with the client's details from the invoice it credits.</summary>
    byte[] RenderCreditNote(CreditNote creditNote, Invoice invoice);
}

public static class StaffMailboxes
{
    public const string Warehouse = "warehouse@superx.local";
    public const string Sales = "sales@superx.local";
}
