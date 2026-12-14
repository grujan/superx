using SuperX.Domain.Common;

namespace SuperX.Domain.Clients;

public enum PaymentMethod
{
    /// <summary>Charged automatically when the order is confirmed.</summary>
    Card = 1,

    /// <summary>Receives an invoice and pays it by bank transfer within the payment terms.</summary>
    BankTransfer = 2,
}

/// <summary>
/// A customer of the shop. Individuals pay by card; companies buy on credit and pay invoices
/// within their payment terms, up to a credit limit.
/// </summary>
public sealed class Client : AggregateRoot
{
    public const int MaxPaymentTermDays = 90;

    private Client()
    {
        Name = string.Empty;
        Email = null!;
        BillingAddress = null!;
    }

    private Client(
        string name,
        EmailAddress email,
        Address billingAddress,
        PaymentMethod paymentMethod,
        int paymentTermDays,
        Money creditLimit,
        string? vatNumber)
    {
        Name = Ensure.NotEmpty(name, "Client name");
        Email = email ?? throw new ArgumentNullException(nameof(email));
        BillingAddress = billingAddress ?? throw new ArgumentNullException(nameof(billingAddress));
        PaymentMethod = paymentMethod;
        PaymentTermDays = paymentTermDays;
        CreditLimit = creditLimit;
        VatNumber = vatNumber;
    }

    public string Name { get; private set; }
    public EmailAddress Email { get; private set; }
    public Address BillingAddress { get; private set; }
    public string? VatNumber { get; private set; }
    public PaymentMethod PaymentMethod { get; private set; }

    /// <summary>Days between the invoice date and its due date. Zero for card payments.</summary>
    public int PaymentTermDays { get; private set; }

    /// <summary>The most a company may owe in unpaid invoices at once.</summary>
    public Money CreditLimit { get; private set; }

    public bool IsBlocked { get; private set; }
    public string? BlockReason { get; private set; }

    public bool PaysOnInvoice => PaymentMethod == PaymentMethod.BankTransfer;

    public static Client Individual(string name, EmailAddress email, Address billingAddress) =>
        new(name, email, billingAddress, PaymentMethod.Card, paymentTermDays: 0, Money.Zero(), vatNumber: null);

    public static Client Company(
        string name,
        EmailAddress email,
        Address billingAddress,
        string vatNumber,
        int paymentTermDays,
        Money creditLimit)
    {
        if (paymentTermDays is < 1 or > MaxPaymentTermDays)
        {
            throw new DomainException("client.invalid_payment_terms", $"Payment terms must be between 1 and {MaxPaymentTermDays} days.");
        }

        Ensure.Positive(creditLimit, "Credit limit");

        return new Client(
            name,
            email,
            billingAddress,
            PaymentMethod.BankTransfer,
            paymentTermDays,
            creditLimit,
            Ensure.NotEmpty(vatNumber, "VAT number", 20));
    }

    public void UpdateContact(EmailAddress email, Address billingAddress)
    {
        Email = email ?? throw new ArgumentNullException(nameof(email));
        BillingAddress = billingAddress ?? throw new ArgumentNullException(nameof(billingAddress));
    }

    public void Block(string reason)
    {
        BlockReason = Ensure.NotEmpty(reason, "Block reason", 500);
        IsBlocked = true;
    }

    public void Unblock()
    {
        IsBlocked = false;
        BlockReason = null;
    }

    public void EnsureCanOrder()
    {
        if (IsBlocked)
        {
            throw new DomainException("client.blocked", $"{Name} cannot place orders: {BlockReason}");
        }
    }

    /// <summary>
    /// Companies may not owe more than their credit limit. <paramref name="outstanding"/> is what they
    /// already owe on open invoices; <paramref name="newAmount"/> is the order about to be invoiced.
    /// </summary>
    public void EnsureCreditAvailable(Money outstanding, Money newAmount)
    {
        if (!PaysOnInvoice)
        {
            return;
        }

        if (outstanding + newAmount > CreditLimit)
        {
            throw new CreditLimitExceededException(Name, CreditLimit, outstanding, newAmount);
        }
    }
}
