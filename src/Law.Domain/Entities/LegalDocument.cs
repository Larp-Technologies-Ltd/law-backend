using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class LegalDocument : BaseEntity
{
    public DocumentTitle Title { get; private set; } = null!;

    public Guid CountryId { get; private set; }

    public Country Country { get; private set; } = null!;

    public Guid TopicId { get; private set; }

    public Topic Topic { get; private set; } = null!;

    private LegalDocument() { }

    private LegalDocument(Guid id, DateTimeOffset createdAtUtc, DocumentTitle title, Country country, Topic topic)
        : base(id, createdAtUtc)
    {
        Title = title;
        Country = country;
        CountryId = country.Id;
        Topic = topic;
        TopicId = topic.Id;
    }

    public static LegalDocument Create(string title, Country country, Topic topic)
    {
        var cleanTitle = DocumentTitle.Create(title);

        if (country is null)
            throw new ArgumentNullException(nameof(country));

        if (topic is null)
            throw new ArgumentNullException(nameof(topic));

        return new LegalDocument(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanTitle, country, topic);
    }

    public void ChangeTitle(string title)
    {
        Title = DocumentTitle.Create(title);
    }

    public void ChangeCountry(Country country)
    {
        if (country is null)
            throw new ArgumentNullException(nameof(country));

        Country = country;
        CountryId = country.Id;
    }

    public void ChangeTopic(Topic topic)
    {
        if (topic is null)
            throw new ArgumentNullException(nameof(topic));

        Topic = topic;
        TopicId = topic.Id;
    }
}
