using Law.Domain.Entities;

namespace Law.Application.Library;

/// <summary>A document and the actual excerpt selected for a particular question.</summary>
public sealed record RetrievedSource(LegalDocument Document, string Excerpt)
{
    /// <summary>The zero-based UTF-16 offset of Excerpt in the saved Content, when known.</summary>
    public int? ExcerptStart { get; init; }

    /// <summary>Uses the first ordinal match of the trimmed quote within this excerpt only.</summary>
    public SourceCitation? TryCreateCitation(string quote)
    {
        var index = Excerpt.AsSpan().IndexOf(quote.AsSpan().Trim(), StringComparison.Ordinal);
        return index < 0 ? null : SourceCitation.Create(quote, Document, ExcerptStart + index);
    }
}
