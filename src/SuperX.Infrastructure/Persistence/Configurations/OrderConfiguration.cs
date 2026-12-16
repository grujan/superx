using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Clients;
using SuperX.Domain.Ordering;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>, IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<Order> order)
    {
        order.ToTable("orders");
        order.Property(o => o.Number).HasMaxLength(32);
        order.HasIndex(o => o.Number).IsUnique();
        order.Property(o => o.CancellationReason).HasMaxLength(500);

        // The back office lists orders newest first.
        order.HasIndex(o => o.PlacedAt);

        order.HasOne<Client>().WithMany().HasForeignKey(o => o.ClientId).OnDelete(DeleteBehavior.Restrict);
        order.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId").OnDelete(DeleteBehavior.Cascade);
        order.Navigation(o => o.Lines).AutoInclude();
    }

    public void Configure(EntityTypeBuilder<OrderLine> line) => line.MapDocumentLine("order_lines");
}
