using MailKit.Security;

namespace SuperX.Infrastructure.Notifications;

/// <summary>The mail server for outgoing email, from the "Smtp" settings. Without a host, emails go to the log.</summary>
public sealed class SmtpOptions
{
    public const string Section = "Smtp";

    public string? Host { get; set; }

    public int Port { get; set; } = 25;

    /// <summary>Auto uses TLS when the server offers it; Mailpit in development doesn't.</summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.Auto;

    /// <summary>Sign in to the server only when a user name is set.</summary>
    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string From { get; set; } = "SuperX <shop@superx.local>";
}
