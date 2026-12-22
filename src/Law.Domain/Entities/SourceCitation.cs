namespace Law.Domain.Entities;

/// <summary>
/// Цитирование фрагмента юридического документа,
/// используемого как источник в ответе.
/// </summary>
public sealed class SourceCitation : BaseEntity
{
    /// <summary>Цитируемый фрагмент документа.</summary>
    public string Excerpt { get; private set; }

    /// <summary>Идентификатор цитируемого документа.</summary>
    public Guid LegalDocumentId { get; private set; }

    /// <summary>Цитируемый документ.</summary>
    public LegalDocument LegalDocument { get; private set; } = null!;

    public SourceCitation(string excerpt, LegalDocument legalDocument)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(excerpt);
        ArgumentNullException.ThrowIfNull(legalDocument);

        Excerpt = excerpt.Trim();
        LegalDocument = legalDocument;
        LegalDocumentId = legalDocument.Id;
    }
}
