using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Catalog;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> article)
    {
        article.ToTable("articles");
        article.Property(a => a.Sku).HasMaxLength(32);
        article.Property(a => a.Name).HasMaxLength(200);
        article.HasIndex(a => a.Sku).IsUnique();

        // Aggregates point at each other by id only, but the database still enforces the link.
        article.HasOne<Category>().WithMany().HasForeignKey(a => a.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
