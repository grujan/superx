namespace SuperX.Application.Tests;

/// <summary>Gives each test its own empty <see cref="TestShop"/> and disposes it afterwards.</summary>
public abstract class ShopTests : IAsyncLifetime
{
    protected TestShop Shop { get; } = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => Shop.DisposeAsync().AsTask();
}
