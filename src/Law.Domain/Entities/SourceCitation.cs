namespace Law.Domain.Entities;

public sealed class SourceCitation : BaseEntity
{
    public const int ExcerptMaxLength = 8192;

    public string Excerpt { get; private set; } = null!;

    /// <summary>The transient zero-based UTF-16 offset of Excerpt in the cited Content.</summary>
    public int? ExcerptStart { get; private set; }

    public Guid LegalDocumentId { get; private set; }

    public LegalDocument LegalDocument { get; private set; } = null!;

    private SourceCitation() { }

    private SourceCitation(Guid id, DateTimeOffset createdAtUtc, string excerpt, LegalDocument legalDocument,
        int? excerptStart)
        : base(id, createdAtUtc)
    {
        Excerpt = excerpt;
        ExcerptStart = excerptStart;
        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
    }

    public static SourceCitation Create(string excerpt, LegalDocument legalDocument) =>
        Create(excerpt, legalDocument, null);

    public static SourceCitation Create(string excerpt, LegalDocument legalDocument, int? excerptStart)
    {
        var cleanExcerpt = NormalizeExcerpt(excerpt);

        if (legalDocument is null)
            throw new ArgumentNullException(nameof(legalDocument));

        if (excerptStart is int start &&
            (legalDocument.Content is not { } content || start < 0 || start > content.Length - cleanExcerpt.Length ||
             !content.AsSpan(start, cleanExcerpt.Length).SequenceEqual(cleanExcerpt.AsSpan())))
            throw new ArgumentException("Диапазон не соответствует цитате в содержимом документа.", nameof(excerptStart));

        return new SourceCitation(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanExcerpt, legalDocument, excerptStart);
    }

    public void ChangeExcerpt(string excerpt)
    {
        Excerpt = NormalizeExcerpt(excerpt);
        ExcerptStart = null;
    }

    private static string NormalizeExcerpt(string? excerpt)
    {
        var cleanExcerpt = excerpt?.Trim();

        if (string.IsNullOrWhiteSpace(cleanExcerpt))
            throw new ArgumentException("Цитата не может быть пустой.", nameof(excerpt));

        if (cleanExcerpt.Length > ExcerptMaxLength)
            throw new ArgumentException($"Цитата не должна превышать {ExcerptMaxLength} символов.", nameof(excerpt));

        return cleanExcerpt;
    }

    public void ChangeLegalDocument(LegalDocument legalDocument)
    {
        if (legalDocument is null)
            throw new ArgumentNullException(nameof(legalDocument));

        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
        ExcerptStart = null;
    }
}
