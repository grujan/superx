using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Catalog;
using SuperX.Domain.Inventory;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class StockItemConfiguration : IEntityTypeConfiguration<StockItem>, IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockItem> stock)
    {
        stock.ToTable("stock_items");
        stock.Property(s => s.Sku).HasMaxLength(32);
        stock.HasOne<Article>().WithOne().HasForeignKey<StockItem>(s => s.ArticleId).OnDelete(DeleteBehavior.Restrict);

        // The movements are an audit trail that only ever grows, so they are not loaded with the
        // stock item (no AutoInclude). A movement the domain adds is still inserted on save.
        stock.HasMany(s => s.Movements).WithOne().HasForeignKey("StockItemId").OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<StockMovement> movement)
    {
        movement.ToTable("stock_movements");
        movement.Property(m => m.Reference).HasMaxLength(64);
    }
}
