namespace Law.Domain.ValueObjects;

public sealed record DocumentTitle
{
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

        return new DocumentTitle(normalized);
    }

    public override string ToString() => Value;
}
