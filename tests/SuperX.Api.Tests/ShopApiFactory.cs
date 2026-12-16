using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace SuperX.Api.Tests;

/// <summary>
/// Runs the real API in memory (no network, no ports) against a real PostgreSQL in a throwaway
/// Docker container. The app migrates the empty database and seeds the demo data on startup,
/// exactly as it does in development.
/// </summary>
public sealed class ShopApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18-alpine").Build();

    public Task InitializeAsync() => _database.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Shop", _database.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("DemoData:Seed", "true");

        // Every test signs in from the same address; only SecurityTests checks the limits.
        builder.UseSetting("RateLimiting:AuthPerMinute", "10000");
        builder.UseSetting("RateLimiting:RequestsPerMinute", "100000");
    }
}

/// <summary>Test classes in this collection share one app and one database, and run one at a time.</summary>
[CollectionDefinition(nameof(ShopApiCollection))]
public sealed class ShopApiCollection : ICollectionFixture<ShopApiFactory>;
