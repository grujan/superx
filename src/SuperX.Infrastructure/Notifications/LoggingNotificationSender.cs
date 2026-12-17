using Microsoft.Extensions.Logging;
using SuperX.Application.Abstractions;

namespace SuperX.Infrastructure.Notifications;

/// <summary>Writes notifications to the log instead of sending them, when no mail server is configured.</summary>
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
