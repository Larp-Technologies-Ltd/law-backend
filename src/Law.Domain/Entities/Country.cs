using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class Country : BaseEntity
{
    public string Name { get; private set; } = null!;

    public CountryCode Code { get; private set; } = null!;

    private Country() { } // Для EF Core

    private Country(string name, CountryCode code)
        : base(Guid.NewGuid(), DateTimeOffset.UtcNow)
    {
        Name = name;
        Code = code;
    }

    public static Country Create(string name, string code)
    {
        // 1. Нормализация
        var cleanName = name?.Trim();

        // 2. Валидация
        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Название страны не может быть пустым.", nameof(name));

        var countryCode = CountryCode.Create(code);

        // 3. Создание
        return new Country(cleanName, countryCode);
    }
}
