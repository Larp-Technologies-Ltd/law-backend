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
            throw new ArgumentException("Title cannot be empty.", nameof(title));

        if (normalized.Length > MaxLength)
            throw new ArgumentException($"Title must not exceed {MaxLength} characters.", nameof(title));

        return new DocumentTitle(normalized);
    }

    public override string ToString() => Value;
}
