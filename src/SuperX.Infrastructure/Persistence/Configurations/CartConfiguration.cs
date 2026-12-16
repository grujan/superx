using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Carts;
using SuperX.Domain.Catalog;
using SuperX.Domain.Clients;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class CartConfiguration : IEntityTypeConfiguration<Cart>, IEntityTypeConfiguration<CartItem>
{
    public void Configure(EntityTypeBuilder<Cart> cart)
    {
        cart.ToTable("carts");

        // One cart per client: a one-to-one relationship gets a unique index on client_id.
        cart.HasOne<Client>().WithOne().HasForeignKey<Cart>(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);

        // An item removed from the list is an orphan, and EF deletes it.
        cart.HasMany(c => c.Items).WithOne().HasForeignKey("CartId").OnDelete(DeleteBehavior.Cascade);
        cart.Navigation(c => c.Items).AutoInclude();
    }

    public void Configure(EntityTypeBuilder<CartItem> item)
    {
        item.ToTable("cart_items");
        item.HasOne<Article>().WithMany().HasForeignKey(i => i.ArticleId).OnDelete(DeleteBehavior.Restrict);
    }
}
