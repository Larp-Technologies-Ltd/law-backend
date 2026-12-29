using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class Country : BaseEntity
{
    public const int NameMaxLength = 256;

    public string Name { get; private set; } = null!;

    public CountryCode Code { get; private set; } = null!;

    private Country() { }

    private Country(Guid id, DateTimeOffset createdAtUtc, string name, CountryCode code)
        : base(id, createdAtUtc)
    {
        Name = name;
        Code = code;
    }

    public static Country Create(string name, string code)
    {
        var cleanName = name?.Trim();

        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Название страны не может быть пустым.", nameof(name));

        if (cleanName.Length > NameMaxLength)
            throw new ArgumentException($"Название страны не должно превышать {NameMaxLength} символов.", nameof(name));

        var countryCode = CountryCode.Create(code);

        return new Country(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanName, countryCode);
    }
}
