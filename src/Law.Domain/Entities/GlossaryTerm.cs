namespace Law.Domain.Entities;

/// <summary>
/// Термин глоссария: юридический термин и его определение.
/// </summary>
public sealed class GlossaryTerm : BaseEntity
{
    /// <summary>Термин.</summary>
    public string Term { get; private set; }

    /// <summary>Определение термина.</summary>
    public string Definition { get; private set; }

    public GlossaryTerm(string term, string definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(term);
        ArgumentException.ThrowIfNullOrWhiteSpace(definition);

        Term = term.Trim();
        Definition = definition.Trim();
    }
}
