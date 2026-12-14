using SuperX.Application.Abstractions;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.Fakes;

/// <summary>
/// Pretends to be a card provider: waits a little (network latency) and declines charges above
/// <see cref="CardLimit"/> so the "card declined" path can be tried out.
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public static readonly Money CardLimit = Money.Eur(5_000m);
    private static readonly TimeSpan Latency = TimeSpan.FromMilliseconds(250);

    public async Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await Task.Delay(Latency, ct);

        return request.Amount > CardLimit
            ? PaymentResult.Failure($"Card declined: limit is {CardLimit}.")
            : PaymentResult.Success(NewTransactionId("ch"));
    }

    public async Task<PaymentResult> RefundAsync(PaymentRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        await Task.Delay(Latency, ct);
        return PaymentResult.Success(NewTransactionId("re"));
    }

    private static string NewTransactionId(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..16];
}
