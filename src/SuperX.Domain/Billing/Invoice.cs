using SuperX.Domain.Clients;
using SuperX.Domain.Common;
using SuperX.Domain.Ordering;

namespace SuperX.Domain.Billing;

public enum InvoiceStatus
{
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,

    /// <summary>Every line was credited (returned or cancelled).</summary>
    Credited = 4,
}

/// <summary>Which invoice line to credit, and how many pieces.</summary>
public readonly record struct CreditLineRequest(Guid InvoiceLineId, int Quantity);

/// <summary>
/// An invoice for a confirmed order. It tracks payments and credit notes, and its
/// <see cref="Balance"/> says who owes whom: positive means the client owes money,
/// negative means the shop owes the client a refund.
/// </summary>
public sealed class Invoice : AggregateRoot
{
    private readonly List<InvoiceLine> _lines = [];
    private readonly List<Payment> _payments = [];

    private Invoice()
    {
        Number = string.Empty;
        OrderNumber = string.Empty;
        ClientName = string.Empty;
        BillingAddress = null!;
    }

    private Invoice(string number, Order order, Client client, DateTimeOffset issuedAt, DateOnly dueDate)
    {
        Number = Ensure.NotEmpty(number, "Invoice number", 32);
        OrderId = order.Id;
        OrderNumber = order.Number;
        ClientId = client.Id;
        ClientName = client.Name;
        BillingAddress = client.BillingAddress;
        PaymentMethod = client.PaymentMethod;
        IssuedAt = issuedAt;
        DueDate = dueDate;
        Status = InvoiceStatus.Issued;
        CreditedAmount = Money.Zero();
    }

    public string Number { get; private set; }
    public Guid OrderId { get; private set; }
    public string OrderNumber { get; private set; }
    public Guid ClientId { get; private set; }

    // Snapshot: the invoice must show the details that were valid when it was issued.
    public string ClientName { get; private set; }
    public Address BillingAddress { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }

    public DateTimeOffset IssuedAt { get; private set; }
    public DateOnly DueDate { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public Money CreditedAmount { get; private set; }

    public IReadOnlyList<InvoiceLine> Lines => _lines.AsReadOnly();
    public IReadOnlyList<Payment> Payments => _payments.AsReadOnly();

    public DocumentTotals Totals => DocumentTotals.Of(_lines);
    public Money Total => Totals.Gross;

    /// <summary>Payments minus refunds.</summary>
    public Money PaidAmount => _payments.Sum(p => p.Amount);

    public Money Balance => Total - CreditedAmount - PaidAmount;
    public Money AmountDue => Money.Max(Balance, Money.Zero(Total.Currency));
    public Money RefundDue => Money.Max(-Balance, Money.Zero(Total.Currency));

    public bool IsOverdue(DateTimeOffset now) =>
        AmountDue.IsPositive && DateOnly.FromDateTime(now.UtcDateTime) > DueDate;

    public static Invoice Issue(string number, Order order, Client client, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(client);

        if (order.Status != OrderStatus.Confirmed)
        {
            throw new DomainException("invoice.order_not_confirmed", $"Order {order.Number} must be confirmed before it can be invoiced.");
        }

        if (order.ClientId != client.Id)
        {
            throw new DomainException("invoice.client_mismatch", $"Order {order.Number} belongs to a different client.");
        }

        var dueDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(client.PaymentTermDays);
        var invoice = new Invoice(number, order, client, now, dueDate);
        invoice._lines.AddRange(order.Lines.Select(line => new InvoiceLine(line)));

        invoice.Raise(new InvoiceIssuedEvent(
            invoice.Id, invoice.Number, client.Id, invoice.Total, invoice.DueDate, client.PaymentMethod, now));
        return invoice;
    }

    public Payment RegisterPayment(Money amount, PaymentMethod method, string reference, DateTimeOffset now)
    {
        Ensure.Positive(amount, "Payment amount");
        if (amount > AmountDue)
        {
            throw new DomainException("invoice.overpayment", $"A payment of {amount} is more than the {AmountDue} due on invoice {Number}.");
        }

        var payment = new Payment(amount, method, reference, now);
        _payments.Add(payment);

        var wasPaid = Status == InvoiceStatus.Paid;
        UpdateStatus();
        if (!wasPaid && Status == InvoiceStatus.Paid)
        {
            Raise(new InvoicePaidEvent(Id, Number, ClientId, now));
        }

        return payment;
    }

    /// <summary>Records money paid back to the client after a credit note.</summary>
    public Payment RegisterRefund(Money amount, string reference, DateTimeOffset now)
    {
        Ensure.Positive(amount, "Refund amount");
        if (amount > RefundDue)
        {
            throw new DomainException("invoice.refund_too_high", $"A refund of {amount} is more than the {RefundDue} owed on invoice {Number}.");
        }

        var refund = new Payment(-amount, PaymentMethod, reference, now);
        _payments.Add(refund);
        UpdateStatus();
        return refund;
    }

    /// <summary>
    /// Credits some or all of the invoiced quantities, for example when goods are returned.
    /// All requested lines are validated before anything changes, so a bad request leaves the
    /// invoice untouched.
    /// </summary>
    public CreditNote IssueCreditNote(
        string number,
        IReadOnlyCollection<CreditLineRequest> requests,
        string reason,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if (Status == InvoiceStatus.Credited)
        {
            throw new DomainException("invoice.already_credited", $"Invoice {Number} has already been fully credited.");
        }

        if (requests.Count == 0)
        {
            throw new DomainException("credit_note.empty", "A credit note needs at least one line.");
        }

        var creditLines = new List<(InvoiceLine Line, int Quantity)>();
        foreach (var group in requests.GroupBy(r => r.InvoiceLineId))
        {
            var line = _lines.Find(l => l.Id == group.Key)
                ?? throw new DomainException("credit_note.unknown_line", $"Invoice {Number} has no line {group.Key}.");

            var quantity = group.Sum(r => Ensure.Positive(r.Quantity, "Credited quantity"));
            line.EnsureCanCredit(quantity);
            creditLines.Add((line, quantity));
        }

        var creditNote = new CreditNote(number, this, creditLines, reason, now);

        foreach (var (line, quantity) in creditLines)
        {
            line.Credit(quantity);
        }

        CreditedAmount += creditNote.Totals.Gross;
        UpdateStatus();

        Raise(new CreditNoteIssuedEvent(creditNote.Id, creditNote.Number, Id, Number, ClientId, creditNote.Totals.Gross, now));
        return creditNote;
    }

    /// <summary>Credits everything that has not been credited yet, for example when an order is cancelled.</summary>
    public CreditNote CreditRemaining(string number, string reason, DateTimeOffset now) =>
        IssueCreditNote(
            number,
            _lines.Where(l => l.CreditableQuantity > 0).Select(l => new CreditLineRequest(l.Id, l.CreditableQuantity)).ToList(),
            reason,
            now);

    private void UpdateStatus() =>
        Status = _lines.TrueForAll(l => l.CreditableQuantity == 0) ? InvoiceStatus.Credited
            : AmountDue.IsZero ? InvoiceStatus.Paid
            : PaidAmount.IsPositive ? InvoiceStatus.PartiallyPaid
            : InvoiceStatus.Issued;
}

public sealed class InvoiceLine : DocumentLine
{
    private InvoiceLine()
    {
    }

    internal InvoiceLine(OrderLine source)
        : base(source.ArticleId, source.Sku, source.Name, source.UnitPrice, source.VatRate, source.Quantity)
    {
    }

    public int CreditedQuantity { get; private set; }
    public int CreditableQuantity => Quantity - CreditedQuantity;

    internal void EnsureCanCredit(int quantity)
    {
        if (quantity > CreditableQuantity)
        {
            throw new DomainException("credit_note.quantity_too_high", $"Cannot credit {quantity} x {Sku}: only {CreditableQuantity} left to credit.");
        }
    }

    internal void Credit(int quantity)
    {
        EnsureCanCredit(quantity);
        CreditedQuantity += quantity;
    }
}

/// <summary>Money received for an invoice. A negative amount is a refund.</summary>
public sealed class Payment : Entity
{
    private Payment() => Reference = string.Empty;

    internal Payment(Money amount, PaymentMethod method, string reference, DateTimeOffset receivedAt)
    {
        Amount = amount;
        Method = method;
        Reference = Ensure.NotEmpty(reference, "Payment reference", 100);
        ReceivedAt = receivedAt;
    }

    public Money Amount { get; private set; }
    public PaymentMethod Method { get; private set; }

    /// <summary>Card transaction id or bank transfer reference.</summary>
    public string Reference { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }
    public bool IsRefund => Amount.IsNegative;
}

public sealed record InvoiceIssuedEvent(
    Guid InvoiceId,
    string Number,
    Guid ClientId,
    Money Total,
    DateOnly DueDate,
    PaymentMethod PaymentMethod,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record InvoicePaidEvent(Guid InvoiceId, string Number, Guid ClientId, DateTimeOffset OccurredAt)
    : IDomainEvent;
