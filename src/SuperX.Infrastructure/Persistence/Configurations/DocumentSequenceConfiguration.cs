using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class DocumentSequenceConfiguration : IEntityTypeConfiguration<DocumentSequence>
{
    public void Configure(EntityTypeBuilder<DocumentSequence> sequence)
    {
        sequence.ToTable("document_sequences");
        sequence.HasKey(s => new { s.Type, s.Year });
        sequence.Property<uint>("Version").IsRowVersion();
    }
}
