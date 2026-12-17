using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SuperX.Application.Abstractions;
using SuperX.Infrastructure;
using SuperX.Infrastructure.Notifications;

namespace SuperX.Application.Tests;

/// <summary>Which sender the infrastructure picks: email with a mail server, the log without one.</summary>
public sealed class NotificationSenderTests
{
    [Fact]
    public async Task Without_a_mail_server_notifications_are_logged()
    {
        await using var services = Build(smtpHost: null);

        var sender = services.GetRequiredService<INotificationSender>();

        Assert.IsType<LoggingNotificationSender>(sender);
        await sender.SendAsync(new Notification("ana@example.com", "Hello", "Body"));
    }

    [Fact]
    public async Task With_a_mail_server_notifications_are_emailed()
    {
        await using var services = Build(smtpHost: "mail.example.com");

        Assert.IsType<SmtpNotificationSender>(services.GetRequiredService<INotificationSender>());
    }

    private static ServiceProvider Build(string? smtpHost)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Smtp:Host"] = smtpHost })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddApplication();
        services.AddInMemoryInfrastructure();
        return services.BuildServiceProvider();
    }
}
