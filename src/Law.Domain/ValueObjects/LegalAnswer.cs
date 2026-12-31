using Law.Domain.Entities;
using Law.Domain.Validation;

namespace Law.Domain.ValueObjects;

public sealed record LegalAnswer
{
    public string Text { get; }

    public IReadOnlyList<SourceCitation> Citations { get; }

    private LegalAnswer(string text, IReadOnlyList<SourceCitation> citations)
    {
        Text = text;
        Citations = citations;
    }

    public static LegalAnswer Create(string text, IEnumerable<SourceCitation> citations)
    {
        var cleanText = DomainText.Required(text, int.MaxValue, "Text", nameof(text));

        ArgumentNullException.ThrowIfNull(citations);

        var snapshot = citations.ToArray();

        if (snapshot.Length == 0)
            throw new ArgumentException("The answer must contain at least one source citation.", nameof(citations));

        if (snapshot.Any(citation => citation is null))
            throw new ArgumentException("The citation list must not contain null elements.", nameof(citations));

        return new LegalAnswer(cleanText, Array.AsReadOnly(snapshot));
    }

    public bool Equals(LegalAnswer? other) =>
        other is not null
        && Text == other.Text
        && Citations.SequenceEqual(other.Citations);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Text);
        foreach (var citation in Citations)
        {
            hash.Add(citation);
        }

        return hash.ToHashCode();
    }
}
