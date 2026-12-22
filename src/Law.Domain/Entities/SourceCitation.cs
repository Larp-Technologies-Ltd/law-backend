namespace Law.Domain.Entities;

public sealed class SourceCitation : BaseEntity
{
    public string Excerpt { get; private set; }

    public Guid LegalDocumentId { get; private set; }

    public LegalDocument LegalDocument { get; private set; } = null!;

    private SourceCitation(string excerpt, LegalDocument legalDocument)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(excerpt);
        ArgumentNullException.ThrowIfNull(legalDocument);

        Excerpt = excerpt.Trim();
        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
    }

    public static SourceCitation Create(string excerpt, LegalDocument legalDocument) => new(excerpt, legalDocument);
}
