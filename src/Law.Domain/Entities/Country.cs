using Law.Domain.ValueObjects;
using Law.Domain.Validation;

namespace Law.Domain.Entities;

public sealed class Country : BaseEntity
{
    public const int NameMaxLength = 256;
    public const int FlagMaxLength = 2048;

    public string Name { get; private set; } = null!;

    public CountryCode Code { get; private set; } = null!;

    public string? NativeName { get; private set; }

    public string? Flag { get; private set; }

    public string? OfficialLanguage { get; private set; }

    private Country() { }

    private Country(Guid id, DateTimeOffset createdAtUtc, string name, CountryCode code,
        string? nativeName, string? flag, string? officialLanguage)
        : base(id, createdAtUtc)
    {
        Name = name;
        Code = code;
        NativeName = nativeName;
        Flag = flag;
        OfficialLanguage = officialLanguage;
    }

    public static Country Create(string name, string code, string? nativeName = null,
        string? flag = null, string? officialLanguage = null)
    {
        var cleanName = DomainText.Required(name, NameMaxLength, "Name", nameof(name));

        var countryCode = CountryCode.Create(code);

        return new Country(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanName, countryCode,
            DomainText.Optional(nativeName, NameMaxLength, "NativeName", nameof(nativeName)),
            DomainText.Optional(flag, FlagMaxLength, "Flag", nameof(flag)),
            DomainText.Optional(officialLanguage, NameMaxLength, "OfficialLanguage", nameof(officialLanguage)));
    }
}
