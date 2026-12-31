using Law.Domain.Validation;

namespace Law.Domain.Entities;

public sealed class Article : BaseEntity
{
    public const int SlugMaxLength = 128;
    public const int LanguageMaxLength = 2;
    public const int TitleMaxLength = 256;
    public const int SummaryMaxLength = 1024;
    public const int BodyMaxLength = 65536;
    public const int SourceUrlMaxLength = 2048;
    public const int SourceReferenceMaxLength = 256;

    public string Slug { get; private set; } = null!;
    public string Language { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string Summary { get; private set; } = null!;
    public string Body { get; private set; } = null!;
    public string SourceUrl { get; private set; } = null!;
    public string SourceReference { get; private set; } = null!;

    private Article() { }

    private Article(Guid id, DateTimeOffset createdAtUtc) : base(id, createdAtUtc) { }

    public static Article Create(
        string slug, string language, string title, string summary, string body, string sourceUrl, string sourceReference)
    {
        if (!IsValidSlug(slug))
            throw new ArgumentException($"Slug must contain 1 to {SlugMaxLength} lowercase Latin letters, digits, and single hyphens between segments.", nameof(slug));
        if (!IsSupportedLanguage(language))
            throw new ArgumentException("Supported article languages are: uk, ru, en.", nameof(language));

        return new Article(Guid.NewGuid(), DateTimeOffset.UtcNow)
        {
            Slug = slug,
            Language = language,
            Title = RequireText(title, TitleMaxLength, nameof(title)),
            Summary = RequireText(summary, SummaryMaxLength, nameof(summary)),
            Body = RequireText(body, BodyMaxLength, nameof(body)),
            SourceUrl = RequireText(sourceUrl, SourceUrlMaxLength, nameof(sourceUrl)),
            SourceReference = RequireText(sourceReference, SourceReferenceMaxLength, nameof(sourceReference))
        };
    }

    public static bool IsSupportedLanguage(string? language) => language is "uk" or "ru" or "en";

    public static bool IsValidSlug(string? slug)
    {
        if (slug is not { Length: > 0 and <= SlugMaxLength })
            return false;

        var needsAlphanumeric = true;
        foreach (var character in slug)
        {
            if (character is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
                needsAlphanumeric = false;
            else if (character == '-' && !needsAlphanumeric)
                needsAlphanumeric = true;
            else
                return false;
        }

        return !needsAlphanumeric;
    }

    private static string RequireText(string value, int maxLength, string parameterName)
    {
        if (value?.Contains('\0') == true)
            throw new ArgumentException($"{parameterName} contains a null character.", parameterName);
        return DomainText.Required(value, maxLength, "Value", parameterName, trim: false);
    }
}
