namespace Law.Domain.ValueObjects;

public sealed record CountryCode
{
    public string Value { get; }

    private CountryCode(string value)
    {
        Value = value;
    }

    public static CountryCode Create(string code)
    {
        var normalized = code?.Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Код страны не может быть пустым.", nameof(code));

        if (normalized.Length != 2 || !normalized.All(c => c is >= 'A' and <= 'Z'))
            throw new ArgumentException(
                "Код страны должен состоять из двух латинских букв (ISO 3166-1 alpha-2).",
                nameof(code));

        return new CountryCode(normalized);
    }

    public override string ToString() => Value;
}
