using Law.Domain.ValueObjects;

namespace Law.Application.Library.Cyber;

public sealed record CyberCountry(string Code, string Name);
public sealed record CyberMaterial(string Country, string Area, string Title, string SourceReference,
    string SourceUrl, string Summary, string Type, string OriginalTitle, string AreaName)
{
    public string Id => $"{Country}:{Area}";
}
public sealed record CyberRow(string Id, CyberMaterial First, CyberMaterial Second)
{
    public string Label => First.AreaName;
}
public sealed record CyberComparison(CyberCountry First, CyberCountry Second, IReadOnlyList<CyberRow> Rows);

internal sealed record CyberEntry(string Country, string Area, string Title, string Reference,
    string Url, string English, string Ukrainian, string Russian, string OriginalTitle,
    string UkrainianTitle, string RussianTitle, string Type = "law")
{
    internal CyberMaterial Localize(string language)
    {
        string Pick(string en, string uk, string ru) => language switch
        {
            "uk" => uk, "ru" => ru, _ => en
        };
        var areaName = Area switch
        {
            "cybersecurity" => Pick("Cybersecurity legislation", "Законодавство про кібербезпеку", "Законодательство о кибербезопасности"),
            "data" => Pick("Personal data protection", "Захист персональних даних", "Защита персональных данных"),
            "incidents" => Pick("Incident reporting", "Повідомлення про інциденти", "Уведомление об инцидентах"),
            "infrastructure" => Pick("Critical infrastructure", "Критична інфраструктура", "Критическая инфраструктура"),
            "liability" => Pick("Cybercrime liability", "Відповідальність за кіберзлочини", "Ответственность за киберпреступления"),
            _ => Area
        };
        return new(Country, Area, Pick(Title, UkrainianTitle, RussianTitle), Reference, Url,
            Pick(English, Ukrainian, Russian), Type, OriginalTitle, areaName);
    }
}

// Editorial references are independent of the document snapshots used for AI citations.
public static class CyberLibrary
{
    private static readonly string[] Areas =
        ["cybersecurity", "data", "incidents", "infrastructure", "liability"];

    private static readonly Dictionary<(string Country, string Area), CyberEntry> Entries =
        CyberCatalog.Germany.Concat(CyberCatalog.Poland).Concat(CyberCatalog.Ukraine)
            .Concat(CyberCatalog.UnitedStates).ToDictionary(e => (e.Country, e.Area));

    public static IReadOnlyList<CyberCountry> Countries(string language) => language switch
    {
        "uk" => [new("DE", "Німеччина"), new("PL", "Польща"), new("UA", "Україна"), new("US", "США")],
        "ru" => [new("DE", "Германия"), new("PL", "Польша"), new("UA", "Украина"), new("US", "США")],
        _ => [new("DE", "Germany"), new("PL", "Poland"), new("UA", "Ukraine"), new("US", "United States")]
    };

    public static CyberComparison? Compare(string? first, string? second, string language)
    {
        var countries = Countries(language);
        var left = CountryCode.TryCreate(first)?.Value;
        var right = CountryCode.TryCreate(second)?.Value;
        if (left == right || countries.FirstOrDefault(c => c.Code == left) is not { } a ||
            countries.FirstOrDefault(c => c.Code == right) is not { } b)
            return null;

        return new(a, b, Areas.Select(area => new CyberRow(area,
            Entries[(a.Code, area)].Localize(language),
            Entries[(b.Code, area)].Localize(language))).ToArray());
    }

    public static IReadOnlyList<CyberMaterial>? Materials(string? country, string? area, string? q, string language,
        string? type = null)
    {
        var countries = Countries(language);
        var code = CountryCode.TryCreate(country)?.Value;
        var category = area?.Trim().ToLowerInvariant();
        var kind = type?.Trim().ToLowerInvariant();
        if ((!string.IsNullOrWhiteSpace(country) && !countries.Any(c => c.Code == code)) ||
            (!string.IsNullOrEmpty(category) && !Areas.Contains(category)) ||
            q is { Length: > 256 } || q?.Any(char.IsControl) == true)
            return null;

        var query = q?.Trim();
        return (from c in countries
                where code is null || c.Code == code
                from id in Areas
                where string.IsNullOrEmpty(category) || id == category
                let item = Entries[(c.Code, id)].Localize(language)
                where string.IsNullOrEmpty(kind) || item.Type == kind
                where string.IsNullOrEmpty(query) ||
                      item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                      item.OriginalTitle.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                      item.AreaName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                      item.SourceReference.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                      item.Summary.Contains(query, StringComparison.OrdinalIgnoreCase)
                select item).ToArray();
    }
}
