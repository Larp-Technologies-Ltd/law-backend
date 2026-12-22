namespace Law.Domain.Entities;

public sealed class GlossaryTerm : BaseEntity
{
    public string Term { get; private set; }

    public string Definition { get; private set; }

    private GlossaryTerm(string term, string definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);
        ArgumentException.ThrowIfNullOrWhiteSpace(definition);

        Term = term.Trim();
        Definition = definition.Trim();
    }

    public static GlossaryTerm Create(string term, string definition) => new(term, definition);
}
