using Law.Domain.ValueObjects;

namespace Law.Domain.Entities;

public sealed class LegalDocument : BaseEntity
{
    public const int DescriptionMaxLength = 4096;
    public const int ContentMaxLength = 1_048_576;
    public const int TypeMaxLength = 64;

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
        var cleanType = NormalizeRequired(type, TypeMaxLength, "Тип документа");
        var cleanDescription = NormalizeOptional(description, DescriptionMaxLength, "Описание документа");
        var cleanContent = NormalizeOptional(content, ContentMaxLength, "Содержимое документа");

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
        Type = NormalizeRequired(type, TypeMaxLength, "Тип документа");
    }

    public void ChangeDescription(string? description)
    {
        Description = NormalizeOptional(description, DescriptionMaxLength, "Описание документа");
    }

    public void ChangeContent(string? content)
    {
        Content = NormalizeOptional(content, ContentMaxLength, "Содержимое документа");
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

    private static string NormalizeRequired(string? value, int maxLength, string fieldName)
    {
        var cleanValue = value?.Trim();

        if (string.IsNullOrWhiteSpace(cleanValue))
            throw new ArgumentException($"{fieldName} не может быть пустым.", nameof(value));

        if (cleanValue.Length > maxLength)
            throw new ArgumentException($"{fieldName} не должно превышать {maxLength} символов.", nameof(value));

        return cleanValue;
    }

    private static string? NormalizeOptional(string? value, int maxLength, string fieldName)
    {
        var cleanValue = value?.Trim();

        if (string.IsNullOrWhiteSpace(cleanValue))
            return null;

        if (cleanValue.Length > maxLength)
            throw new ArgumentException($"{fieldName} не должно превышать {maxLength} символов.", nameof(value));

        return cleanValue;
    }
}
