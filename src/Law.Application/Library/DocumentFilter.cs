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
    {
        try
        {
            return new DocumentFilter(
                string.IsNullOrWhiteSpace(country) ? null : CountryCode.Create(country),
                topicId);
        }
        catch (ArgumentException exception)
        {
            throw new RequestValidationException("country", exception.Message);
        }
    }
}
