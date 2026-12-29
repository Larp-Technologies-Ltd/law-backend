namespace Law.Domain.Entities;

public sealed class GlossaryTerm : BaseEntity
{
    public const int TermMaxLength = 256;
    public const int DefinitionMaxLength = 8192;

    public string Term { get; private set; } = null!;

    public string Definition { get; private set; } = null!;

    private GlossaryTerm() { }

    private GlossaryTerm(Guid id, DateTimeOffset createdAtUtc, string term, string definition)
        : base(id, createdAtUtc)
    {
        Term = term;
        Definition = definition;
    }

    public static GlossaryTerm Create(string term, string definition)
    {
        var cleanTerm = NormalizeTerm(term);
        var cleanDefinition = NormalizeDefinition(definition);

        return new GlossaryTerm(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanTerm, cleanDefinition);
    }

    public void RenameTerm(string term)
    {
        Term = NormalizeTerm(term);
    }

    public void ChangeDefinition(string definition)
    {
        Definition = NormalizeDefinition(definition);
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
