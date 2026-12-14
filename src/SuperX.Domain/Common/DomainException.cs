namespace SuperX.Domain.Common;

/// <summary>
/// A business rule was broken. <see cref="Code"/> is a stable, machine-readable key
/// (for example "stock.insufficient") that the API can return to clients.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string code, string message)
        : base(message) => Code = code;

    public string Code { get; }
}

public sealed class InsufficientStockException(string sku, int requested, int available)
    : DomainException(
        "stock.insufficient",
        $"Not enough stock for {sku}: requested {requested}, available {available}.")
{
    public string Sku { get; } = sku;
    public int Requested { get; } = requested;
    public int Available { get; } = available;
}

public sealed class InvalidStatusTransitionException(string document, string currentStatus, string action)
    : DomainException(
        $"{document}.invalid_status",
        $"Cannot {action} {document} while it is {currentStatus}.");

public sealed class CreditLimitExceededException(string clientName, Money creditLimit, Money outstanding, Money requested)
    : DomainException(
        "client.credit_limit_exceeded",
        $"{clientName} would exceed the credit limit of {creditLimit}: {outstanding} is unpaid and this order adds {requested}.");
