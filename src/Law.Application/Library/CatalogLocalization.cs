namespace Law.Application.Library;

public static class CatalogLocalization
{
    private static readonly (string En, string Uk, string Ru)[] TopicNames =
    [
        ("Constitutional law", "Конституційне право", "Конституционное право"),
        ("Information law", "Інформаційне право", "Информационное право"),
        ("Cybersecurity", "Кібербезпека", "Кибербезопасность"),
        ("Cybersecurity and data protection", "Кібербезпека та захист даних", "Кибербезопасность и защита данных"),
        ("Personal data protection", "Захист персональних даних", "Защита персональных данных")
    ];

    public static string Pick(string code, string en, string uk, string ru) =>
        code switch { "uk" => uk, "ru" => ru, _ => en };

    public static CountryDto Localize(this CountryDto country, string code) =>
        country.Code switch
        {
            "UA" => Display(country, Pick(code, "Ukraine", "Україна", "Украина"), "Україна", "🇺🇦", "uk"),
            "US" => Display(country, Pick(code, "United States", "США", "США"), "United States", "🇺🇸", "en"),
            "PL" => Display(country, Pick(code, "Poland", "Польща", "Польша"), "Polska", "🇵🇱", "pl"),
            "NO" => Display(country, Pick(code, "Norway", "Норвегія", "Норвегия"), "Norge", "🇳🇴", "no"),
            "DE" => Display(country, Pick(code, "Germany", "Німеччина", "Германия"), "Deutschland", "🇩🇪", "de"),
            "RU" => country with { Name = Pick(code, "Russia", "Росія", "Россия") },
            _ => country
        };

    public static TopicDto Localize(this TopicDto topic, string code)
    {
        foreach (var (en, uk, ru) in TopicNames)
            if (topic.Name == en || topic.Name == uk || topic.Name == ru)
                return topic with { Name = Pick(code, en, uk, ru) };
        return topic;
    }

    private static CountryDto Display(CountryDto country, string name, string nativeName, string flag, string language) =>
        country with
        {
            Name = name, NativeName = country.NativeName ?? nativeName,
            Flag = country.Flag ?? flag, OfficialLanguage = country.OfficialLanguage ?? language
        };
}
