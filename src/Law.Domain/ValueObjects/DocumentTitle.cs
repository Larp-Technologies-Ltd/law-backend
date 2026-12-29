namespace Law.Domain.ValueObjects;

public sealed record DocumentTitle
{
    public const int MaxLength = 512;

    public string Value { get; }

    private DocumentTitle(string value)
    {
        Value = value;
    }

    public static DocumentTitle Create(string title)
    {
        var normalized = title?.Trim();

        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Заголовок документа не может быть пустым.", nameof(title));

        if (normalized.Length > MaxLength)
            throw new ArgumentException($"Заголовок документа не должен превышать {MaxLength} символов.", nameof(title));

        return new DocumentTitle(normalized);
    }

    public override string ToString() => Value;
}
