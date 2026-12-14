using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SuperX.Application.Abstractions;
using SuperX.Infrastructure.Fakes;
using SuperX.Infrastructure.InMemory;
using SuperX.Infrastructure.Notifications;

namespace SuperX.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInMemoryInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<InMemoryStore>();
        services.AddSingleton<IDocumentNumberGenerator, InMemoryDocumentNumberGenerator>();
        services.AddScoped(typeof(IRepository<>), typeof(InMemoryRepository<>));
        services.AddScoped<IUnitOfWork, InMemoryUnitOfWork>();

        services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        services.TryAddSingleton<INotificationSender, LoggingNotificationSender>();
        return services;
    }
}
