namespace Law.Domain.Entities;

public sealed class LegalDocument : BaseEntity
{
    public string Title { get; private set; }

    public Guid CountryId { get; private set; }

    public Country Country { get; private set; } = null!;

    public Guid TopicId { get; private set; }

    public Topic Topic { get; private set; } = null!;

    private LegalDocument(string title, Country country, Topic topic)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(country);
        ArgumentNullException.ThrowIfNull(topic);

        Title = title.Trim();
        Country = country;
        CountryId = country.Id;
        Topic = topic;
        TopicId = topic.Id;
    }

    public static LegalDocument Create(string title, Country country, Topic topic) => new(title, country, topic);
}
