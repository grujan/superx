using Microsoft.Extensions.Logging;
using SuperX.Application.Abstractions;
using SuperX.Domain.Billing;
using SuperX.Domain.Clients;
using SuperX.Domain.Common;

namespace SuperX.Application.Billing;

/// <summary>Charges and refunds card invoices through the payment gateway.</summary>
public sealed partial class PaymentProcessor(
    IPaymentGateway gateway,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<PaymentProcessor> logger)
{
    public static readonly TimeSpan GatewayTimeout = TimeSpan.FromSeconds(10);

    /// <returns><c>true</c> if the card was charged and the invoice is now paid.</returns>
    public async Task<bool> TryChargeCardAsync(Invoice invoice, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        if (invoice.PaymentMethod != PaymentMethod.Card || !invoice.AmountDue.IsPositive)
        {
            return false;
        }

        var amount = invoice.AmountDue;
        var result = await CallGatewayAsync(
            token => gateway.ChargeAsync(new PaymentRequest(invoice.ClientId, invoice.Number, amount), token),
            "charge",
            invoice.Number,
            ct);

        if (result is not { Succeeded: true, TransactionId: { } transactionId })
        {
            return false;
        }

        invoice.RegisterPayment(amount, PaymentMethod.Card, transactionId, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    /// <returns><c>true</c> if money owed to the client was refunded to their card.</returns>
    public async Task<bool> TryRefundCardAsync(Invoice invoice, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        if (!invoice.RefundDue.IsPositive)
        {
            return false;
        }

        var amount = invoice.RefundDue;
        if (invoice.PaymentMethod != PaymentMethod.Card)
        {
            LogBankRefundDue(invoice.Number, amount);
            return false;
        }

        var result = await CallGatewayAsync(
            token => gateway.RefundAsync(new PaymentRequest(invoice.ClientId, invoice.Number, amount), token),
            "refund",
            invoice.Number,
            ct);

        if (result is not { Succeeded: true, TransactionId: { } transactionId })
        {
            return false;
        }

        invoice.RegisterRefund(amount, transactionId, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    private async Task<PaymentResult?> CallGatewayAsync(
        Func<CancellationToken, Task<PaymentResult>> call,
        string operation,
        string invoiceNumber,
        CancellationToken ct)
    {
        // Our own timeout, linked to the caller's token: whichever fires first cancels the call.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(GatewayTimeout);

        try
        {
            var result = await call(timeout.Token);
            if (!result.Succeeded)
            {
                LogGatewayFailed(operation, invoiceNumber, result.Error);
            }

            return result;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Our timeout fired, not the caller's token: report it instead of failing the whole request.
            LogGatewayTimedOut(operation, invoiceNumber, GatewayTimeout);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Invoice {InvoiceNumber}: {Amount} must be paid back by bank transfer")]
    private partial void LogBankRefundDue(string invoiceNumber, Money amount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Card {Operation} for invoice {InvoiceNumber} failed: {Error}")]
    private partial void LogGatewayFailed(string operation, string invoiceNumber, string? error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Card {Operation} for invoice {InvoiceNumber} timed out after {Timeout}")]
    private partial void LogGatewayTimedOut(string operation, string invoiceNumber, TimeSpan timeout);
}
