namespace Law.Domain.Entities;

public sealed class GlossaryTerm : BaseEntity
{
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
        var cleanTerm = term?.Trim();
        var cleanDefinition = definition?.Trim();

        if (string.IsNullOrWhiteSpace(cleanTerm))
            throw new ArgumentException("Термин не может быть пустым.", nameof(term));

        if (string.IsNullOrWhiteSpace(cleanDefinition))
            throw new ArgumentException("Определение не может быть пустым.", nameof(definition));

        return new GlossaryTerm(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanTerm, cleanDefinition);
    }

    public void RenameTerm(string term)
    {
        var cleanTerm = term?.Trim();

        if (string.IsNullOrWhiteSpace(cleanTerm))
            throw new ArgumentException("Термин не может быть пустым.", nameof(term));

        Term = cleanTerm;
    }

    public void ChangeDefinition(string definition)
    {
        var cleanDefinition = definition?.Trim();

        if (string.IsNullOrWhiteSpace(cleanDefinition))
            throw new ArgumentException("Определение не может быть пустым.", nameof(definition));

        Definition = cleanDefinition;
    }
}
