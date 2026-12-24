namespace Law.Domain.Entities;

public sealed class SourceCitation : BaseEntity
{
    public string Excerpt { get; private set; } = null!;

    public Guid LegalDocumentId { get; private set; }

    public LegalDocument LegalDocument { get; private set; } = null!;

    private SourceCitation() { } // Для EF Core

    private SourceCitation(string excerpt, LegalDocument legalDocument)
        : base(Guid.NewGuid(), DateTimeOffset.UtcNow)
    {
        Excerpt = excerpt;
        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
    }

    public static SourceCitation Create(string excerpt, LegalDocument legalDocument)
    {
        var cleanExcerpt = NormalizeExcerpt(excerpt);

        ArgumentNullException.ThrowIfNull(legalDocument);

        return new SourceCitation(cleanExcerpt, legalDocument);
    }

    public void ChangeExcerpt(string excerpt)
    {
        Excerpt = NormalizeExcerpt(excerpt);
    }

    public void ChangeLegalDocument(LegalDocument legalDocument)
    {
        ArgumentNullException.ThrowIfNull(legalDocument);

        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
    }

    private static string NormalizeExcerpt(string excerpt)
    {
        var normalized = excerpt?.Trim();

        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Цитата не может быть пустой.", nameof(excerpt));

        return normalized;
    }
}
