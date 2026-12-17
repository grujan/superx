using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using SuperX.Application.Abstractions;

namespace SuperX.Infrastructure.Notifications;

/// <summary>Sends notifications as email, with MailKit. In development they land in Mailpit.</summary>
public sealed partial class SmtpNotificationSender(IOptions<SmtpOptions> options, ILogger<SmtpNotificationSender> logger)
    : INotificationSender
{
    public async Task SendAsync(Notification notification, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var smtp = options.Value;

        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(smtp.From));
        message.To.Add(MailboxAddress.Parse(notification.To));
        message.Subject = notification.Subject;

        var body = new BodyBuilder { TextBody = $"{notification.Body}\n\nKind regards,\nSuperX" };
        foreach (var file in notification.Attachments)
        {
            body.Attachments.Add(file.FileName, file.Content, ContentType.Parse(file.ContentType));
        }

        message.Body = body.ToMessageBody();

        // One connection per email keeps this simple and safe to call in parallel (SmtpClient is
        // not thread-safe). A busy shop would reuse connections or hand emails to a queue.
        using var client = new SmtpClient();
        await client.ConnectAsync(smtp.Host ?? throw new InvalidOperationException("Smtp:Host is not set."), smtp.Port, smtp.Security, ct);
        if (!string.IsNullOrEmpty(smtp.UserName))
        {
            await client.AuthenticateAsync(smtp.UserName, smtp.Password ?? string.Empty, ct);
        }

        await client.SendAsync(message, ct);
        await client.DisconnectAsync(quit: true, ct);

        LogSent(notification.To, notification.Subject, notification.Attachments.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Email sent to {To}: {Subject} ({Attachments} attachments)")]
    private partial void LogSent(string to, string subject, int attachments);
}
