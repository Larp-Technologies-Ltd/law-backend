namespace Law.Domain.Entities;

public sealed class SourceCitation : BaseEntity
{
    public const int ExcerptMaxLength = 8192;

    public string Excerpt { get; private set; } = null!;

    public Guid LegalDocumentId { get; private set; }

    public LegalDocument LegalDocument { get; private set; } = null!;

    private SourceCitation() { }

    private SourceCitation(Guid id, DateTimeOffset createdAtUtc, string excerpt, LegalDocument legalDocument)
        : base(id, createdAtUtc)
    {
        Excerpt = excerpt;
        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
    }

    public static SourceCitation Create(string excerpt, LegalDocument legalDocument)
    {
        var cleanExcerpt = excerpt?.Trim();

        if (string.IsNullOrWhiteSpace(cleanExcerpt))
            throw new ArgumentException("Цитата не может быть пустой.", nameof(excerpt));

        if (cleanExcerpt.Length > ExcerptMaxLength)
            throw new ArgumentException($"Цитата не должна превышать {ExcerptMaxLength} символов.", nameof(excerpt));

        if (legalDocument is null)
            throw new ArgumentNullException(nameof(legalDocument));

        return new SourceCitation(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanExcerpt, legalDocument);
    }

    public void ChangeExcerpt(string excerpt)
    {
        var cleanExcerpt = excerpt?.Trim();

        if (string.IsNullOrWhiteSpace(cleanExcerpt))
            throw new ArgumentException("Цитата не может быть пустой.", nameof(excerpt));

        if (cleanExcerpt.Length > ExcerptMaxLength)
            throw new ArgumentException($"Цитата не должна превышать {ExcerptMaxLength} символов.", nameof(excerpt));

        Excerpt = cleanExcerpt;
    }

    public void ChangeLegalDocument(LegalDocument legalDocument)
    {
        if (legalDocument is null)
            throw new ArgumentNullException(nameof(legalDocument));

        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
    }
}
