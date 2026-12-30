using Law.Domain.Validation;
using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class LegalDocument : BaseEntity
{
    public const int DescriptionMaxLength = 4096;
    public const int ContentMaxLength = 1_048_576;
    public const int ContentSha256Length = 64;
    public const int TypeMaxLength = 64;

    public Guid? ActId { get; private set; }

    public int Version { get; private set; } = 1;

    public string? ContentSha256 { get; private set; }

    public string? PublicationUrl { get; private set; }

    public DateOnly? PublishedAt { get; private set; }

    // The catalogue's choice of revision does not establish legal force.
    public bool IsSelected { get; private set; } = true;

    public DocumentTitle Title { get; private set; } = null!;

    public string? Description { get; private set; }

    public string? Content { get; private set; }

    public string Type { get; private set; } = null!;

    public DateOnly? AdoptedAt { get; private set; }

    public DateOnly? EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public Guid CountryId { get; private set; }

    public Country Country { get; private set; } = null!;

    public Guid TopicId { get; private set; }

    public Topic Topic { get; private set; } = null!;

    private readonly List<LawSource> _lawSources = new();

    public IReadOnlyCollection<LawSource> LawSources => _lawSources.AsReadOnly();

    private LegalDocument() { }

    private LegalDocument(
        Guid id,
        DateTimeOffset createdAtUtc,
        DocumentTitle title,
        Country country,
        Topic topic,
        string type,
        string? description,
        string? content,
        DateOnly? adoptedAt,
        DateOnly? effectiveFrom,
        DateOnly? effectiveTo)
        : base(id, createdAtUtc)
    {
        Title = title;
        Country = country;
        CountryId = country.Id;
        Topic = topic;
        TopicId = topic.Id;
        Type = type;
        Description = description;
        Content = content;
        AdoptedAt = adoptedAt;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }

    public static LegalDocument Create(
        string title,
        Country country,
        Topic topic,
        string type,
        string? description = null,
        string? content = null,
        DateOnly? adoptedAt = null,
        DateOnly? effectiveFrom = null,
        DateOnly? effectiveTo = null)
    {
        if (country is null)
            throw new ArgumentNullException(nameof(country));

        if (topic is null)
            throw new ArgumentNullException(nameof(topic));

        var cleanTitle = DocumentTitle.Create(title);
        var cleanType = DomainText.Required(type, TypeMaxLength, "Тип документа", nameof(type));
        var cleanDescription = DomainText.Optional(description, DescriptionMaxLength, "Описание документа", nameof(description));
        var cleanContent = DomainText.Optional(content, ContentMaxLength, "Содержимое документа", nameof(content));

        ValidateDates(effectiveFrom, effectiveTo);

        return new LegalDocument(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            cleanTitle,
            country,
            topic,
            cleanType,
            cleanDescription,
            cleanContent,
            adoptedAt,
            effectiveFrom,
            effectiveTo);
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

    public void ChangeType(string type)
    {
        Type = DomainText.Required(type, TypeMaxLength, "Тип документа", nameof(type));
    }

    public void ChangeDescription(string? description)
    {
        Description = DomainText.Optional(description, DescriptionMaxLength, "Описание документа", nameof(description));
    }

    public void ChangeContent(string? content)
    {
        if (ActId.HasValue)
            throw new InvalidOperationException("Текст сохранённой редакции нельзя изменить: импортируйте новую редакцию.");

        Content = DomainText.Optional(content, ContentMaxLength, "Содержимое документа", nameof(content));
    }

    public void ChangeDates(DateOnly? adoptedAt, DateOnly? effectiveFrom, DateOnly? effectiveTo)
    {
        ValidateDates(effectiveFrom, effectiveTo);

        AdoptedAt = adoptedAt;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
    }

    public void AddLawSource(LawSource source)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        if (_lawSources.Any(item => item.Id == source.Id))
            return;

        _lawSources.Add(source);
    }

    public void RemoveLawSource(LawSource source)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        _lawSources.RemoveAll(item => item.Id == source.Id);
    }

    private static void ValidateDates(DateOnly? effectiveFrom, DateOnly? effectiveTo)
    {
        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveTo.Value < effectiveFrom.Value)
            throw new ArgumentException("Дата окончания действия не может быть раньше даты начала действия.", nameof(effectiveTo));
    }
}
