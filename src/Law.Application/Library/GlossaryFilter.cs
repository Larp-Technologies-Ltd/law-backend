using Law.Application.Validation;
using Law.Domain.ValueObjects;

namespace Law.Application.Library;

public sealed record GlossaryFilter
{
    public CountryCode Country { get; }
    public string Language { get; }

    public GlossaryFilter(string? country, string? language)
    {
        try
        {
            Country = CountryCode.Create(country ?? string.Empty);
        }
        catch (ArgumentException exception)
        {
            throw new RequestValidationException("country", exception.Message);
        }

        try
        {
            Language = LanguageCode.Normalize(language);
        }
        catch (ArgumentException exception)
        {
            throw new RequestValidationException("language", exception.Message);
        }
    }
}
