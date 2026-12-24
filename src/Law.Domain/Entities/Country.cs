using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class Country : BaseEntity
{
    public string Name { get; private set; } = null!;

    public CountryCode Code { get; private set; } = null!;

    private Country() { }

    private Country(string name, CountryCode code)
        : base(Guid.NewGuid(), DateTimeOffset.UtcNow)
    {
        Name = name;
        Code = code;
    }

    public static Country Create(string name, string code)
    {
        var cleanName = name?.Trim();

        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Название страны не может быть пустым.", nameof(name));

        var countryCode = CountryCode.Create(code);

        return new Country(cleanName, countryCode);
    }
}
