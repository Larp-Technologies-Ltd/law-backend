namespace Law.Application.Validation;

public enum ValidationError
{
    CountryCode, LanguageCode, SupportedLanguage, ArticleSlug, QueryLength, QueryNullCharacter,
    PageMinimum, PageMaximum, PageSize, MessagesRequired, MessageCount, NullMessage, Role,
    ContentRequired, ContentLength, TotalLength, UserRequired, ModelLength, ModelFormat
}

/// <summary>An invalid application request, with a field name suitable for API clients.</summary>
public sealed class RequestValidationException(string field, ValidationError error, int? limit = null)
    : Exception($"Invalid {field}: {error}.")
{
    public string Field { get; } = field;
    public ValidationError Error { get; } = error;
    public int? Limit { get; } = limit;
}
