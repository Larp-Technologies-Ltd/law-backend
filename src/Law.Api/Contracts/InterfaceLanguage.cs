using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Application.Validation;

namespace Law.Api.Contracts;

public static class InterfaceLanguage
{
    public static void SetInterfaceLanguage(this HttpRequest request, string language) =>
        request.HttpContext.Items[typeof(InterfaceLanguage)] = language;

    public static string Preferred(this HttpRequest request)
    {
        if (request.HttpContext.Items[typeof(InterfaceLanguage)] is string selected)
            return selected;
        if (request.Path.StartsWithSegments("/api/countries") || request.Path.StartsWithSegments("/api/topics")
            || request.Path.StartsWithSegments("/api/documents") || request.Path.StartsWithSegments("/api/articles"))
        {
            var values = request.Query["language"];
            var language = values.Count == 1 ? values[0]?.Trim().ToLowerInvariant() : null;
            if (language is "en" or "uk" or "ru")
                return language;
        }
        return request.GetTypedHeaders().AcceptLanguage
            .Where(tag => (tag.Quality ?? 1) > 0)
            .OrderByDescending(tag => tag.Quality ?? 1)
            .Select(tag => AIRequest.NormalizeInterfaceLanguage(tag.Value.Value))
            .FirstOrDefault(code => code is not null) ?? "en";
    }

    public static ValidationFailure? SelectLanguage(this HttpRequest request, string? language, out string code)
    {
        var selected = language?.Trim().ToLowerInvariant();
        if (selected is "en" or "uk" or "ru" && request.Query["language"].Count == 1)
        {
            code = selected;
            return null;
        }
        code = request.Preferred();
        return request.Query.ContainsKey("language") ? new("language", ValidationError.SupportedLanguage) : null;
    }

    public static string Pick(this string code, string en, string uk, string ru) =>
        code switch { "uk" => uk, "ru" => ru, _ => en };

    public static CountryDto Localize(this CountryDto country, string code)
    {
        return country.Code switch
        {
            "UA" => Display(code.Pick("Ukraine", "Україна", "Украина"), "Україна", "🇺🇦", "uk"),
            "US" => Display(code.Pick("United States", "США", "США"), "United States", "🇺🇸", "en"),
            "PL" => Display(code.Pick("Poland", "Польща", "Польша"), "Polska", "🇵🇱", "pl"),
            "NO" => Display(code.Pick("Norway", "Норвегія", "Норвегия"), "Norge", "🇳🇴", "no"),
            "DE" => Display(code.Pick("Germany", "Німеччина", "Германия"), "Deutschland", "🇩🇪", "de"),
            "RU" => country with { Name = code.Pick("Russia", "Росія", "Россия") },
            _ => country
        };

        CountryDto Display(string name, string nativeName, string flag, string language) => country with
        {
            Name = name, NativeName = country.NativeName ?? nativeName,
            Flag = country.Flag ?? flag, OfficialLanguage = country.OfficialLanguage ?? language
        };
    }

    public static TopicDto Localize(this TopicDto topic, string code) => topic with
    {
        Name = topic.Name switch
        {
            "Конституционное право" => code.Pick("Constitutional law", "Конституційне право", topic.Name),
            "Информационное право" => code.Pick("Information law", "Інформаційне право", topic.Name),
            "Кибербезопасность" or "Кібербезпека" or "Cybersecurity" =>
                code.Pick("Cybersecurity", "Кібербезпека", "Кибербезопасность"),
            "Кибербезопасность и защита данных" or "Кібербезпека та захист даних" or "Cybersecurity and data protection" =>
                code.Pick("Cybersecurity and data protection", "Кібербезпека та захист даних", "Кибербезопасность и защита данных"),
            "Защита персональных данных" or "Захист персональних даних" or "Personal data protection" =>
                code.Pick("Personal data protection", "Захист персональних даних", "Защита персональных данных"),
            _ => topic.Name
        }
    };
}
