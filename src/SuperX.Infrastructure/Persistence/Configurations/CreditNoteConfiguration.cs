using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SuperX.Domain.Billing;
using SuperX.Domain.Clients;

namespace SuperX.Infrastructure.Persistence.Configurations;

internal sealed class CreditNoteConfiguration
    : IEntityTypeConfiguration<CreditNote>, IEntityTypeConfiguration<CreditNoteLine>
{
    public void Configure(EntityTypeBuilder<CreditNote> creditNote)
    {
        creditNote.ToTable("credit_notes");
        creditNote.Property(c => c.Number).HasMaxLength(32);
        creditNote.HasIndex(c => c.Number).IsUnique();
        creditNote.Property(c => c.InvoiceNumber).HasMaxLength(32);
        creditNote.Property(c => c.Reason).HasMaxLength(1000);

        creditNote.HasOne<Invoice>().WithMany().HasForeignKey(c => c.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        creditNote.HasOne<Client>().WithMany().HasForeignKey(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);

        creditNote.HasMany(c => c.Lines).WithOne().HasForeignKey("CreditNoteId").OnDelete(DeleteBehavior.Cascade);
        creditNote.Navigation(c => c.Lines).AutoInclude();
    }

    public void Configure(EntityTypeBuilder<CreditNoteLine> line)
    {
        line.MapDocumentLine("credit_note_lines");
        line.HasOne<InvoiceLine>().WithMany().HasForeignKey(l => l.InvoiceLineId).OnDelete(DeleteBehavior.Restrict);
    }
}
