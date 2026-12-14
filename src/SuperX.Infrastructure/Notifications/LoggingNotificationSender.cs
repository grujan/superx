using Microsoft.Extensions.Logging;
using SuperX.Application.Abstractions;

namespace SuperX.Infrastructure.Notifications;

/// <summary>Writes notifications to the log. Replaced by a real SMTP sender in PR 5.</summary>
public sealed partial class LoggingNotificationSender(ILogger<LoggingNotificationSender> logger) : INotificationSender
{
    public Task SendAsync(Notification notification, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        LogNotification(notification.To, notification.Subject);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification to {To}: {Subject}")]
    private partial void LogNotification(string to, string subject);
}
