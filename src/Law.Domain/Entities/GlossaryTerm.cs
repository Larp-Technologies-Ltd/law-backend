namespace Law.Domain.Entities;

public sealed class GlossaryTerm : BaseEntity
{
    public string Term { get; private set; } = null!;

    public string Definition { get; private set; } = null!;

    private GlossaryTerm() { } // Для EF Core

    private GlossaryTerm(string term, string definition)
        : base(Guid.NewGuid(), DateTimeOffset.UtcNow)
    {
        Term = term;
        Definition = definition;
    }

    public static GlossaryTerm Create(string term, string definition)
    {
        var cleanTerm = NormalizeRequired(term, nameof(term), "Термин не может быть пустым.");
        var cleanDefinition = NormalizeRequired(definition, nameof(definition), "Определение не может быть пустым.");

        return new GlossaryTerm(cleanTerm, cleanDefinition);
    }

    public void RenameTerm(string term)
    {
        Term = NormalizeRequired(term, nameof(term), "Термин не может быть пустым.");
    }

    public void ChangeDefinition(string definition)
    {
        Definition = NormalizeRequired(definition, nameof(definition), "Определение не может быть пустым.");
    }

    private static string NormalizeRequired(string value, string paramName, string errorMessage)
    {
        var normalized = value?.Trim();

        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException(errorMessage, paramName);

        return normalized;
    }
}
