using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Application.Validation;

namespace Law.Api.Contracts;

internal static class InterfaceLanguage
{
    public static string Preferred(this HttpRequest request) =>
        request.GetTypedHeaders().AcceptLanguage
            .Where(tag => (tag.Quality ?? 1) > 0)
            .OrderByDescending(tag => tag.Quality ?? 1)
            .Select(tag => AIRequest.NormalizeInterfaceLanguage(tag.Value.Value))
            .FirstOrDefault(code => code is not null) ?? "en";

    public static string SelectLanguage(this HttpRequest request, string? language)
    {
        if (!request.Query.ContainsKey("language"))
            return request.Preferred();
        var code = language?.Trim().ToLowerInvariant();
        if (code is not ("en" or "uk" or "ru") || request.Query["language"].Count != 1)
            throw new RequestValidationException("language", "Supported languages: en, uk, ru.");
        return code;
    }

    public static string Pick(this string code, string en, string uk, string ru) =>
        code switch { "uk" => uk, "ru" => ru, _ => en };

    public static CountryDto Localize(this CountryDto country, string code) => country with
    {
        Name = country.Code switch
        {
            "UA" => code.Pick("Ukraine", "Україна", "Украина"),
            "US" => code.Pick("United States", "США", "США"),
            "PL" => code.Pick("Poland", "Польща", "Польша"),
            "NO" => code.Pick("Norway", "Норвегія", "Норвегия"),
            "RU" => code.Pick("Russia", "Росія", "Россия"),
            _ => country.Name
        }
    };

    public static TopicDto Localize(this TopicDto topic, string code) => topic with
    {
        Name = topic.Name switch
        {
            "Конституционное право" => code.Pick("Constitutional law", "Конституційне право", topic.Name),
            "Информационное право" => code.Pick("Information law", "Інформаційне право", topic.Name),
            _ => topic.Name
        }
    };
}
