using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Billing;
using SuperX.Domain.Clients;
using SuperX.Domain.Ordering;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration
    : IEntityTypeConfiguration<Invoice>, IEntityTypeConfiguration<InvoiceLine>, IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Invoice> invoice)
    {
        invoice.ToTable("invoices");
        invoice.Property(i => i.Number).HasMaxLength(32);
        invoice.HasIndex(i => i.Number).IsUnique();
        invoice.Property(i => i.OrderNumber).HasMaxLength(32);
        invoice.Property(i => i.ClientName).HasMaxLength(200);
        invoice.HasIndex(i => i.IssuedAt);

        // One invoice per order.
        invoice.HasOne<Order>().WithOne().HasForeignKey<Invoice>(i => i.OrderId).OnDelete(DeleteBehavior.Restrict);
        invoice.HasOne<Client>().WithMany().HasForeignKey(i => i.ClientId).OnDelete(DeleteBehavior.Restrict);

        invoice.HasMany(i => i.Lines).WithOne().HasForeignKey("InvoiceId").OnDelete(DeleteBehavior.Cascade);
        invoice.HasMany(i => i.Payments).WithOne().HasForeignKey("InvoiceId").OnDelete(DeleteBehavior.Cascade);
        invoice.Navigation(i => i.Lines).AutoInclude();
        invoice.Navigation(i => i.Payments).AutoInclude();
    }

    public void Configure(EntityTypeBuilder<InvoiceLine> line) => line.MapDocumentLine("invoice_lines");

    public void Configure(EntityTypeBuilder<Payment> payment)
    {
        payment.ToTable("payments");
        payment.Property(p => p.Reference).HasMaxLength(100);
    }
}
