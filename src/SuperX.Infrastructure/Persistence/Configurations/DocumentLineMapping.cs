using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Catalog;
using SuperX.Domain.Common;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal static class DocumentLineMapping
{
    /// <summary>
    /// Maps the columns every priced line shares. Each kind of line gets its own table: lines of
    /// orders, invoices and credit notes are never queried together.
    /// </summary>
    public static void MapDocumentLine<TLine>(this EntityTypeBuilder<TLine> line, string table)
        where TLine : DocumentLine
    {
        line.ToTable(table);
        line.Property(l => l.Sku).HasMaxLength(32);
        line.Property(l => l.Name).HasMaxLength(200);
        line.HasOne<Article>().WithMany().HasForeignKey(l => l.ArticleId).OnDelete(DeleteBehavior.Restrict);
    }
}
