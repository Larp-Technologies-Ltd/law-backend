using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class LegalDocument : BaseEntity
{
    public DocumentTitle Title { get; private set; } = null!;

    public Guid CountryId { get; private set; }

    public Country Country { get; private set; } = null!;

    public Guid TopicId { get; private set; }

    public Topic Topic { get; private set; } = null!;

    private LegalDocument() { } // Для EF Core

    private LegalDocument(DocumentTitle title, Country country, Topic topic)
        : base(Guid.NewGuid(), DateTimeOffset.UtcNow)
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

        ArgumentNullException.ThrowIfNull(country);
        ArgumentNullException.ThrowIfNull(topic);

        return new LegalDocument(cleanTitle, country, topic);
    }

    public void ChangeTitle(string title)
    {
        Title = DocumentTitle.Create(title);
    }

    public void ChangeCountry(Country country)
    {
        ArgumentNullException.ThrowIfNull(country);

        Country = country;
        CountryId = country.Id;
    }

    public void ChangeTopic(Topic topic)
    {
        ArgumentNullException.ThrowIfNull(topic);

        Topic = topic;
        TopicId = topic.Id;
    }
}
