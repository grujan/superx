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

/// <summary>Sends messages to clients or staff. Console output for now; email with PDF attachments in PR 5.</summary>
public interface INotificationSender
{
    Task SendAsync(Notification notification, CancellationToken ct = default);
}

public sealed record Notification(string To, string Subject, string Body);

public static class StaffMailboxes
{
    public const string Warehouse = "warehouse@superx.local";
    public const string Sales = "sales@superx.local";
}
