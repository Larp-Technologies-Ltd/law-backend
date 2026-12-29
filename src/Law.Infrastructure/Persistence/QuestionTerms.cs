using System.Text.RegularExpressions;

namespace Law.Infrastructure.Persistence;

internal static partial class QuestionTerms
{
    // "simple" FTS is language-neutral. Common question words are removed so they
    // cannot alone make an unrelated legal document look like a match.
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "what", "which", "when", "where", "does", "the", "for", "and", "how", "are", "that", "with",
        "is", "of", "in", "on", "to", "an", "or", "by", "as", "be", "at", "it",
        "що", "які", "яка", "який", "якою", "яке", "коли", "для", "про", "згідно", "закон", "закону",
        "jakie", "jaki", "jest", "oraz", "które", "dla",
        "hva", "hvilke", "hvilken", "det", "som", "har", "for",
        "что", "какие", "какой", "как", "для", "это", "закона"
    };

    private static readonly Dictionary<string, HashSet<string>> CountryNames = new(StringComparer.Ordinal)
    {
        ["UA"] = new(StringComparer.OrdinalIgnoreCase)
            { "україна", "україни", "україні", "україну", "україною", "ukraine", "ukrainian" },
        ["US"] = new(StringComparer.OrdinalIgnoreCase) { "united", "states", "america", "american", "usa" },
        ["PL"] = new(StringComparer.OrdinalIgnoreCase) { "polska", "polski", "polsce", "poland", "polish" },
        ["NO"] = new(StringComparer.OrdinalIgnoreCase) { "norge", "noreg", "norway", "norwegian" }
    };

    public static string CreateQuery(string question, string? countryCode)
    {
        var terms = WordPattern().Matches(question)
            .Select(match => match.Value.ToLowerInvariant())
            .Where(term => term.Length is >= 2 and <= 64 && !StopWords.Contains(term)
                && !(countryCode is not null && CountryNames.TryGetValue(countryCode, out var names) && names.Contains(term)))
            .Distinct(StringComparer.Ordinal)
            .Take(16);

        // Tokens contain only Unicode letters/numbers and are never inserted into SQL.
        return string.Join(" OR ", terms);
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}
