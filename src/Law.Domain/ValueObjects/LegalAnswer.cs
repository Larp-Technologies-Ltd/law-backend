using Law.Domain.Entities;

namespace Law.Domain.ValueObjects;

/// <summary>
/// Юридический ответ со списком цитирований источников.
/// Иммутабельный value object: сравнивается по значению (текст и цитирования).
/// </summary>
public sealed class LegalAnswer : IEquatable<LegalAnswer>
{
    /// <summary>Текст ответа.</summary>
    public string Text { get; }

    /// <summary>Цитирования источников, на которых основан ответ.</summary>
    public IReadOnlyList<SourceCitation> Citations { get; }

    public LegalAnswer(string text, IEnumerable<SourceCitation> citations)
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

    /// <inheritdoc/>
    public bool Equals(LegalAnswer? other)
    {
        if (other is null || Text != other.Text || Citations.Count != other.Citations.Count)
        {
            return false;
        }

        for (var i = 0; i < Citations.Count; i++)
        {
            if (!Citations[i].Equals(other.Citations[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as LegalAnswer);

    /// <inheritdoc/>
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
