using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class GlossaryTerm : BaseEntity
{
    public const int TermMaxLength = 256;
    public const int DefinitionMaxLength = 8192;
    public const int SourceUrlMaxLength = 2048;
    public const int SourceReferenceMaxLength = 256;

    public string Term { get; private set; } = null!;

    public string Definition { get; private set; } = null!;

    public string? SourceUrl { get; private set; }
    public string? SourceReference { get; private set; }

    // Только для записей до миграции страна и язык могут отсутствовать.
    public Guid? CountryId { get; private set; }
    public Country? Country { get; private set; }
    public string? Language { get; private set; }

    private GlossaryTerm() { }

    private GlossaryTerm(Guid id, DateTimeOffset createdAtUtc, string term, string definition)
        : base(id, createdAtUtc)
    {
        Term = term;
        Definition = definition;
    }

    public static GlossaryTerm Create(string term, string definition, Country country, string language)
    {
        ArgumentNullException.ThrowIfNull(country);
        var cleanTerm = NormalizeTerm(term);
        var cleanDefinition = NormalizeDefinition(definition);

        return new GlossaryTerm(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanTerm, cleanDefinition)
        {
            Country = country,
            CountryId = country.Id,
            Language = LanguageCode.Normalize(language)
        };
    }

    public void RenameTerm(string term)
    {
        var cleanTerm = NormalizeTerm(term);
        if (Term == cleanTerm)
            return;

        Term = cleanTerm;
        ClearSource();
    }

    public void ChangeDefinition(string definition)
    {
        var cleanDefinition = NormalizeDefinition(definition);
        if (Definition == cleanDefinition)
            return;

        Definition = cleanDefinition;
        ClearSource();
    }

    private void ClearSource()
    {
        SourceUrl = null;
        SourceReference = null;
    }

    private static string NormalizeTerm(string? term)
    {
        var cleanTerm = term?.Trim();

        if (string.IsNullOrWhiteSpace(cleanTerm))
            throw new ArgumentException("Термин не может быть пустым.", nameof(term));

        if (cleanTerm.Length > TermMaxLength)
            throw new ArgumentException($"Термин не должен превышать {TermMaxLength} символов.", nameof(term));

        return cleanTerm;
    }

    private static string NormalizeDefinition(string? definition)
    {
        var cleanDefinition = definition?.Trim();

        if (string.IsNullOrWhiteSpace(cleanDefinition))
            throw new ArgumentException("Определение не может быть пустым.", nameof(definition));

        if (cleanDefinition.Length > DefinitionMaxLength)
            throw new ArgumentException($"Определение не должно превышать {DefinitionMaxLength} символов.", nameof(definition));

        return cleanDefinition;
    }
}
