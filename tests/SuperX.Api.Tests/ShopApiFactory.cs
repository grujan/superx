using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace SuperX.Api.Tests;

/// <summary>
/// Runs the real API in memory (no network, no ports) against a real PostgreSQL and a real mail
/// server (Mailpit), each in a throwaway Docker container. The app migrates the empty database
/// and seeds the demo data on startup, exactly as it does in development.
/// </summary>
public sealed class ShopApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const ushort SmtpPort = 1025;
    private const ushort MailpitApiPort = 8025;

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18-alpine").Build();

    private readonly IContainer _mail = new ContainerBuilder("axllent/mailpit:v1.35")
        .WithPortBinding(SmtpPort, assignRandomHostPort: true)
        .WithPortBinding(MailpitApiPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(MailpitApiPort).ForPath("/livez")))
        .Build();

    /// <summary>The emails the app sent, read from Mailpit.</summary>
    public Mailbox Mailbox { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_database.StartAsync(), _mail.StartAsync());
        Mailbox = new Mailbox(new HttpClient
        {
            BaseAddress = new Uri($"http://{_mail.Hostname}:{_mail.GetMappedPublicPort(MailpitApiPort)}"),
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await Task.WhenAll(_database.DisposeAsync().AsTask(), _mail.DisposeAsync().AsTask());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Shop", _database.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("DemoData:Seed", "true");
        builder.UseSetting("Smtp:Host", _mail.Hostname);
        builder.UseSetting("Smtp:Port", _mail.GetMappedPublicPort(SmtpPort).ToString(System.Globalization.CultureInfo.InvariantCulture));

        // Every test signs in from the same address; only SecurityTests checks the limits.
        builder.UseSetting("RateLimiting:AuthPerMinute", "10000");
        builder.UseSetting("RateLimiting:RequestsPerMinute", "100000");
    }
}

/// <summary>Test classes in this collection share one app and one database, and run one at a time.</summary>
[CollectionDefinition(nameof(ShopApiCollection))]
public sealed class ShopApiCollection : ICollectionFixture<ShopApiFactory>;
