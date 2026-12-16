using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Clients;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> client)
    {
        client.ToTable("clients");
        client.Property(c => c.Name).HasMaxLength(200);
        client.Property(c => c.VatNumber).HasMaxLength(20);
        client.Property(c => c.BlockReason).HasMaxLength(500);
        client.HasIndex(c => c.Email).IsUnique();
    }
}
