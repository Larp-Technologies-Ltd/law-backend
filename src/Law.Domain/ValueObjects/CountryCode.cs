namespace Law.Domain.ValueObjects;

public sealed record CountryCode
{
    public string Value { get; }

    private CountryCode(string value)
    {
        Value = value;
    }

    public static CountryCode Create(string code) => TryCreate(code)
        ?? throw new ArgumentException("Country code must contain two Latin letters.", nameof(code));

    public static CountryCode? TryCreate(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();

        return normalized is { Length: 2 } && normalized.All(char.IsAsciiLetter)
            ? new CountryCode(normalized) : null;
    }

    public override string ToString() => Value;
}
