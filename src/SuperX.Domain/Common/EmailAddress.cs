using System.Net.Mail;

namespace SuperX.Domain.Common;

/// <summary>A validated, lower-cased email address.</summary>
public sealed record EmailAddress
{
    public EmailAddress(string value)
    {
        var trimmed = value?.Trim() ?? string.Empty;

        // MailAddress also accepts "Name <a@b.com>"; requiring Address == input rejects that form.
        if (trimmed.Length is 0 or > 254
            || !MailAddress.TryCreate(trimmed, out var parsed)
            || parsed.Address != trimmed)
        {
            throw new DomainException("email.invalid", $"'{value}' is not a valid email address.");
        }

        Value = trimmed.ToLowerInvariant();
    }

    public string Value { get; }

    public override string ToString() => Value;
}
