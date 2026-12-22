namespace Law.Domain.Entities;

/// <summary>
/// Юридический документ (закон, кодекс, подзаконный акт),
/// относящийся к конкретной стране и теме.
/// </summary>
public sealed class LegalDocument : BaseEntity
{
    /// <summary>Название документа.</summary>
    public string Title { get; private set; }

    /// <summary>Идентификатор страны, к которой относится документ.</summary>
    public Guid CountryId { get; private set; }

    /// <summary>Страна, к которой относится документ.</summary>
    public Country Country { get; private set; } = null!;

    /// <summary>Идентификатор темы, к которой относится документ.</summary>
    public Guid TopicId { get; private set; }

    /// <summary>Тема, к которой относится документ.</summary>
    public Topic Topic { get; private set; } = null!;

    public LegalDocument(string title, Country country, Topic topic)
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
}
