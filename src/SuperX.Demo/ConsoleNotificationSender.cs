using SuperX.Application.Abstractions;

namespace SuperX.Demo;

/// <summary>"Sends" notifications by printing them, after a short delay that stands in for SMTP.</summary>
internal sealed class ConsoleNotificationSender : INotificationSender
{
    public async Task SendAsync(Notification notification, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        await Task.Delay(TimeSpan.FromMilliseconds(100), ct);
        Out.Mail(notification.To, notification.Subject, notification.Body);
        foreach (var file in notification.Attachments)
        {
            Out.Attachment(file.FileName, file.Content.Length);
        }
    }
}
