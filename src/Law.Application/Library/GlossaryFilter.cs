using Law.Application.Validation;
using Law.Domain.ValueObjects;

namespace Law.Application.Library;

public sealed record GlossaryFilter
{
    public CountryCode Country { get; }
    public string Language { get; }

    private GlossaryFilter(CountryCode country, string language)
    {
        Country = country;
        Language = language;
    }

    public static ValidationFailure? TryCreate(string? country, string? language, out GlossaryFilter? filter)
    {
        filter = null;
        if (CountryCode.TryCreate(country) is not { } code)
            return new("country", ValidationError.CountryCode);
        if (LanguageCode.TryNormalize(language) is not { } lang)
            return new("language", ValidationError.LanguageCode);
        filter = new GlossaryFilter(code, lang);
        return null;
    }
}
