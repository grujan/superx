using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using SuperX.Application;
using SuperX.Application.Abstractions;
using SuperX.Demo;
using SuperX.Infrastructure;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

// A clock we control, so the demo can jump forward in time and let invoices become overdue.
var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
builder.Services.AddSingleton<TimeProvider>(clock);
builder.Services.AddSingleton(clock);

builder.Services.AddSingleton<INotificationSender, ConsoleNotificationSender>();
builder.Services.AddApplication();
builder.Services.AddInMemoryInfrastructure();
builder.Services.AddScoped<ShopScenario>();

using var host = builder.Build();

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

await using var scope = host.Services.CreateAsyncScope();
await scope.ServiceProvider.GetRequiredService<ShopScenario>().RunAsync(cancellation.Token);
