using Law.Domain.Entities;

namespace Law.Domain.ValueObjects;

public sealed class LegalAnswer : IEquatable<LegalAnswer>
{
    public string Text { get; }

    public IReadOnlyList<SourceCitation> Citations { get; }

    private LegalAnswer(string text, IEnumerable<SourceCitation> citations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(citations);

        var snapshot = citations.ToList();
        if (snapshot.Count == 0)
        {
            throw new ArgumentException("Answer must contain at least one source citation.", nameof(citations));
        }

        if (snapshot.Any(citation => citation is null))
        {
            throw new ArgumentException("Citation list must not contain null elements.", nameof(citations));
        }

        Text = text.Trim();
        Citations = snapshot;
    }

    public static LegalAnswer Create(string text, IEnumerable<SourceCitation> citations) => new(text, citations);

    public bool Equals(LegalAnswer? other) =>
        other is not null
        && Text == other.Text
        && Citations.SequenceEqual(other.Citations);

    public override bool Equals(object? obj) => Equals(obj as LegalAnswer);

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
