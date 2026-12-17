using Microsoft.Extensions.Logging.Abstractions;
using SuperX.Application.Clients;
using SuperX.Application.Common;
using SuperX.Application.Contracts;
using SuperX.Application.Events;
using SuperX.Application.Users;
using SuperX.Domain.Common;
using SuperX.Domain.Users;

namespace SuperX.Application.Tests;

/// <summary>Accounts and sign-in.</summary>
public sealed class UserTests : ShopTests
{
    private const string Password = "correct horse battery";

    private AuthService Auth => Shop.Get<AuthService>();

    private UserService Users => Shop.Get<UserService>();

    [Fact]
    public async Task A_new_customer_can_sign_in_and_sees_their_client()
    {
        var user = await Auth.RegisterCustomerAsync(new RegisterCustomerRequest("Mia", "mia@example.com", Password, TestShop.Address));

        Assert.NotNull(await Auth.SignInAsync("MIA@example.com", Password));
        Assert.Null(await Auth.SignInAsync("mia@example.com", "wrong password"));
        Assert.Null(await Auth.SignInAsync("nobody@example.com", Password));
        Assert.Null(await Auth.SignInAsync("not an email", Password));
        var profile = await Auth.GetProfileAsync(user.Id);
        Assert.Equal(user.ClientId, profile.Client!.Id);
        Assert.Empty(profile.User.Permissions);
    }

    [Fact]
    public async Task An_email_can_have_only_one_account()
    {
        await Auth.RegisterCustomerAsync(new RegisterCustomerRequest("Mia", "mia@example.com", Password, TestShop.Address));

        await Assert.ThrowsAsync<ConflictException>(
            () => Auth.RegisterCustomerAsync(new RegisterCustomerRequest("Mia", "mia@example.com", Password, TestShop.Address)));
        await Assert.ThrowsAsync<ConflictException>(
            () => Users.CreateAsync(new CreateUserRequest("Mia", "mia@example.com", Password, UserRole.Sales)));
    }

    [Fact]
    public async Task A_deactivated_user_cannot_sign_in_until_activated_again()
    {
        var admin = await Users.CreateAsync(new CreateUserRequest("Admin", "admin@example.com", Password, UserRole.Admin));
        var sales = await Users.CreateAsync(new CreateUserRequest("Sam", "sam@example.com", Password, UserRole.Sales));

        await Users.SetActiveAsync(sales.Id, active: false, currentUserId: admin.Id);
        Assert.Null(await Auth.SignInAsync("sam@example.com", Password));
        Assert.False(await Auth.IsActiveAsync(sales.Id));

        await Users.SetActiveAsync(sales.Id, active: true, currentUserId: admin.Id);
        Assert.True(await Auth.IsActiveAsync(sales.Id));
        Assert.Contains(Permission.ProcessOrders, (await Auth.SignInAsync("sam@example.com", Password))!.Permissions);
    }

    [Fact]
    public async Task Admins_cannot_lock_themselves_out()
    {
        var admin = await Users.CreateAsync(new CreateUserRequest("Admin", "admin@example.com", Password, UserRole.Admin));

        var error = await Assert.ThrowsAsync<DomainException>(() => Users.SetActiveAsync(admin.Id, active: false, currentUserId: admin.Id));

        Assert.Equal("user.cannot_deactivate_self", error.Code);
    }

    [Fact]
    public async Task A_customer_login_needs_an_existing_client()
    {
        var company = await Shop.CompanyAsync();

        var error = await Assert.ThrowsAsync<DomainException>(
            () => Users.CreateAsync(new CreateUserRequest("Buyer", "buyer@example.com", Password, UserRole.Customer)));
        await Assert.ThrowsAsync<NotFoundException>(
            () => Users.CreateAsync(new CreateUserRequest("Buyer", "buyer@example.com", Password, UserRole.Customer, Guid.NewGuid())));
        var buyer = await Users.CreateAsync(new CreateUserRequest("Buyer", "buyer@example.com", Password, UserRole.Customer, company));

        Assert.Equal("user.client_required", error.Code);
        Assert.Equal(company, buyer.ClientId);
        Assert.Single(await Users.ListAsync());
        Assert.Single(await Shop.Get<ClientService>().ListAsync());
    }

    [Fact]
    public async Task Every_permission_belongs_to_at_least_one_staff_role()
    {
        var granted = Enum.GetValues<UserRole>().SelectMany(RolePermissions.Of).ToHashSet();

        Assert.Equal(Permission.All.Order(), granted.Order());
        Assert.Empty(RolePermissions.Of(UserRole.Customer));
        Assert.Equal([UserRole.Warehouse, UserRole.Admin], RolePermissions.With(Permission.ShipOrders));
    }

    [Fact]
    public async Task A_failing_event_handler_is_logged_and_the_others_still_run()
    {
        var after = new RecordingHandler();
        var dispatcher = new DomainEventDispatcher([new FailingHandler(), after], NullLogger<DomainEventDispatcher>.Instance);

        await dispatcher.DispatchAsync([new TestEvent(DateTimeOffset.UtcNow)]);

        Assert.Equal(1, after.Handled);
    }

    private sealed record TestEvent(DateTimeOffset OccurredAt) : IDomainEvent;

    private sealed class FailingHandler : DomainEventHandler<TestEvent>
    {
        protected override Task HandleEventAsync(TestEvent domainEvent, CancellationToken ct) =>
            throw new InvalidOperationException("Handler failed");
    }

    private sealed class RecordingHandler : DomainEventHandler<TestEvent>
    {
        public int Handled { get; private set; }

        protected override Task HandleEventAsync(TestEvent domainEvent, CancellationToken ct)
        {
            Handled++;
            return Task.CompletedTask;
        }
    }
}
