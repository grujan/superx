using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SuperX.Application.Abstractions;
using SuperX.Infrastructure.Documents;
using SuperX.Infrastructure.Fakes;
using SuperX.Infrastructure.InMemory;
using SuperX.Infrastructure.Notifications;
using SuperX.Infrastructure.Persistence;
using SuperX.Infrastructure.Security;

namespace SuperX.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Stores the shop in PostgreSQL, using the connection string named "Shop".</summary>
    public static IServiceCollection AddPostgresInfrastructure(this IServiceCollection services)
    {
        // The connection string is read when the first DbContext is created, not now, so tests
        // can still replace it after the app has registered its services.
        services.AddDbContext<ShopDbContext>((provider, options) => options
            .UseNpgsql(
                provider.GetRequiredService<IConfiguration>().GetConnectionString("Shop")
                    ?? throw new InvalidOperationException("The connection string 'Shop' is missing."),

                // Load each auto-included collection with its own query: one JOIN over an invoice's
                // lines and payments would repeat every line once per payment.
                npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .UseSnakeCaseNamingConvention());

        // The readiness probe: the app is ready when it can reach its database.
        services.AddHealthChecks().AddDbContextCheck<ShopDbContext>("database");

        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IDocumentNumberGenerator, EfDocumentNumberGenerator>();
        return services.AddExternalServices();
    }

    /// <summary>Keeps the shop in memory: no database needed, everything is lost on exit.</summary>
    public static IServiceCollection AddInMemoryInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<InMemoryStore>();
        services.AddSingleton<IDocumentNumberGenerator, InMemoryDocumentNumberGenerator>();
        services.AddScoped(typeof(IRepository<>), typeof(InMemoryRepository<>));
        services.AddScoped<IUnitOfWork, InMemoryUnitOfWork>();
        return services.AddExternalServices();
    }

    /// <summary>Creates the database or applies the migrations it is missing.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ShopDbContext>().Database.MigrateAsync(ct);
    }

    private static IServiceCollection AddExternalServices(this IServiceCollection services)
    {
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        services.AddSingleton<IPdfRenderer, QuestPdfRenderer>();

        // Email when a mail server is configured, otherwise the log. TryAdd lets a host (the
        // console demo) bring its own sender.
        services.AddOptions<SmtpOptions>().BindConfiguration(SmtpOptions.Section);
        services.TryAddSingleton<INotificationSender>(provider =>
            string.IsNullOrEmpty(provider.GetRequiredService<IOptions<SmtpOptions>>().Value.Host)
                ? ActivatorUtilities.CreateInstance<LoggingNotificationSender>(provider)
                : ActivatorUtilities.CreateInstance<SmtpNotificationSender>(provider));
        return services;
    }
}
