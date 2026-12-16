using Microsoft.EntityFrameworkCore;
using SuperX.Domain.Common;
using SuperX.Infrastructure.Persistence.Converters;

namespace SuperX.Infrastructure.Persistence;

/// <summary>
/// The shop's PostgreSQL database. Each aggregate is mapped in its own class under
/// <c>Configurations</c>; the rules that hold for every entity are applied here.
/// </summary>
public sealed class ShopDbContext(DbContextOptions<ShopDbContext> options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Value objects with several fields become columns of the table that uses them
        // (price_amount, price_currency), with no table or key of their own.
        configurationBuilder.ComplexProperties<Money>();
        configurationBuilder.ComplexProperties<Address>();

        // Value objects with a single field are stored as that value.
        configurationBuilder.Properties<VatRate>().HaveConversion<VatRateConverter>().HavePrecision(5, 4);
        configurationBuilder.Properties<EmailAddress>().HaveConversion<EmailAddressConverter>().HaveMaxLength(254);

        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ShopDbContext).Assembly);

        var entityTypes = modelBuilder.Model.GetEntityTypes()
            .Select(t => t.ClrType)
            .Where(t => t.IsAssignableTo(typeof(Entity)))
            .ToList();

        foreach (var type in entityTypes)
        {
            var entity = modelBuilder.Entity(type);

            // The domain creates its own ids. Without this, EF would take a new line added to an
            // order it loaded for an existing row (its id is already set) and try to update it.
            entity.Property(nameof(Entity.Id)).ValueGeneratedNever();

            if (type.IsAssignableTo(typeof(AggregateRoot)))
            {
                entity.Ignore(nameof(AggregateRoot.DomainEvents));

                // Optimistic concurrency: a uint row version maps to the xmin system column, which
                // PostgreSQL changes on every update. If the row changed after we read it, the
                // UPDATE matches nothing and EF throws instead of overwriting the other change.
                entity.Property<uint>("Version").IsRowVersion();
            }
        }
    }
}
