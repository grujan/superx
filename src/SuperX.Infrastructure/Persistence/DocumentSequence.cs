using SuperX.Application.Abstractions;

namespace SuperX.Infrastructure.Persistence;

/// <summary>The last number handed out for one document type in one year.</summary>
internal sealed class DocumentSequence(DocumentType type, int year)
{
    public DocumentType Type { get; private set; } = type;
    public int Year { get; private set; } = year;
    public int LastNumber { get; private set; }

    public int Next() => ++LastNumber;
}
