using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SuperX.Application.Billing;
using SuperX.Application.Carts;
using SuperX.Application.Catalog;
using SuperX.Application.Clients;
using SuperX.Application.Events;
using SuperX.Application.Inventory;
using SuperX.Application.Ordering;
using SuperX.Application.Users;

namespace SuperX.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // TryAdd lets the host (tests, the console demo) register a fake clock first.
        services.TryAddSingleton(TimeProvider.System);

        services.AddScoped<CatalogService>();
        services.AddScoped<ClientService>();
        services.AddScoped<CartService>();
        services.AddScoped<CheckoutService>();
        services.AddScoped<OrderService>();
        services.AddScoped<InventoryService>();
        services.AddScoped<BillingService>();
        services.AddScoped<BillingDocuments>();
        services.AddScoped<PaymentProcessor>();
        services.AddScoped<AuthService>();
        services.AddScoped<UserService>();

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        // Register every concrete event handler in this assembly.
        var handlerTypes = typeof(DependencyInjection).Assembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IDomainEventHandler).IsAssignableFrom(t));
        foreach (var handlerType in handlerTypes)
        {
            services.AddScoped(typeof(IDomainEventHandler), handlerType);
        }

        return services;
    }
}
