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
        // 1. Нормализация
        var normalized = title?.Trim();

        // 2. Валидация
        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Заголовок документа не может быть пустым.", nameof(title));

        // 3. Создание
        return new DocumentTitle(normalized);
    }

    public override string ToString() => Value;
}
