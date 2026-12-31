using Law.Application.Validation;
using Law.Domain.ValueObjects;

namespace Law.Application.Library;

public sealed record DocumentFilter
{
    public CountryCode? Country { get; }
    public Guid? TopicId { get; }

    private DocumentFilter(CountryCode? country, Guid? topicId)
    {
        Country = country;
        TopicId = topicId;
    }

    public static DocumentFilter Create(string? country, Guid? topicId)
        => TryCreate(country, topicId, out var filter) is { } error ? throw error.ToException() : filter!;

    public static ValidationFailure? TryCreate(string? country, Guid? topicId, out DocumentFilter? filter)
    {
        var code = CountryCode.TryCreate(country);
        if (code is null && !string.IsNullOrWhiteSpace(country))
        {
            filter = null;
            return new("country", ValidationError.CountryCode);
        }
        filter = new DocumentFilter(code, topicId);
        return null;
    }
}
