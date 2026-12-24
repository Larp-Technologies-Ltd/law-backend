using Law.Domain.Entities;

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
        // 1. Нормализация
        var cleanText = text?.Trim();

        // 2. Валидация
        if (string.IsNullOrWhiteSpace(cleanText))
            throw new ArgumentException("Текст ответа не может быть пустым.", nameof(text));

        if (citations is null)
            throw new ArgumentNullException(nameof(citations));

        var snapshot = citations.ToArray();

        if (snapshot.Length == 0)
            throw new ArgumentException("Ответ должен содержать хотя бы одну ссылку на источник.", nameof(citations));

        if (snapshot.Any(citation => citation is null))
            throw new ArgumentException("Список ссылок не должен содержать null-элементы.", nameof(citations));

        // 3. Создание (защитная копия, недоступная для изменения извне)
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
