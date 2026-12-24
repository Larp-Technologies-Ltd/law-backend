namespace Law.Domain.ValueObjects;

/// <summary>
/// ISO 3166-1 alpha-2 country code.
/// </summary>
public sealed record CountryCode
{
    public string Value { get; }

    private CountryCode(string value)
    {
        Value = value;
    }

    public static CountryCode Create(string code)
    {
        // 1. Нормализация
        var normalized = code?.Trim().ToUpperInvariant();

        // 2. Валидация
        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Код страны не может быть пустым.", nameof(code));

        if (normalized.Length != 2 || !normalized.All(c => c is >= 'A' and <= 'Z'))
            throw new ArgumentException(
                "Код страны должен состоять из двух латинских букв (ISO 3166-1 alpha-2).",
                nameof(code));

        // 3. Создание
        return new CountryCode(normalized);
    }

    public override string ToString() => Value;
}
