using SuperX.Application.Abstractions;

namespace SuperX.Infrastructure.Persistence;

/// <summary>
/// Takes the next number from the <c>document_sequences</c> table. The counter is saved in the
/// same transaction as the document, so a use case that fails uses up no number. Two use cases
/// numbering at the same time both change the counter's row, so the second to save gets a
/// concurrency conflict instead of a duplicate number.
/// </summary>
internal sealed class EfDocumentNumberGenerator(ShopDbContext db) : IDocumentNumberGenerator
{
    public async Task<string> NextAsync(DocumentType type, DateTimeOffset at, CancellationToken ct = default)
    {
        var sequences = db.Set<DocumentSequence>();
        var sequence = await sequences.FindAsync([type, at.Year], ct);
        if (sequence is null)
        {
            sequence = new DocumentSequence(type, at.Year);
            sequences.Add(sequence);
        }

        return DocumentNumber.Format(type, at.Year, sequence.Next());
    }
}
