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
        CatalogLocalization.Pick(code, en, uk, ru);
}
