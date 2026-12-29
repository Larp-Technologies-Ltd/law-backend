using Law.Domain.Validation;

namespace Law.Domain.Entities;

public sealed class LawSource : BaseEntity
{
    public const int NameMaxLength = 256;
    public const int UrlMaxLength = 2048;
    public const int TypeMaxLength = 64;
    public const int DescriptionMaxLength = 4096;
    public const int TitleMaxLength = 256;
    public const int PublisherMaxLength = 256;

    public string Name { get; private set; } = null!;

    public string Title { get; private set; } = null!;

    public string? Publisher { get; private set; }

    public string Url { get; private set; } = null!;

    public string Type { get; private set; } = null!;

    public DateOnly? PublishedAt { get; private set; }

    public string? Description { get; private set; }

    private readonly List<LegalDocument> _legalDocuments = new();

    public IReadOnlyCollection<LegalDocument> LegalDocuments => _legalDocuments.AsReadOnly();

    private LawSource() { }

    private LawSource(
        Guid id,
        DateTimeOffset createdAtUtc,
        string name,
        string url,
        string type,
        DateOnly? publishedAt,
        string? description,
        string title,
        string? publisher)
        : base(id, createdAtUtc)
    {
        Name = name;
        Url = url;
        Type = type;
        PublishedAt = publishedAt;
        Description = description;
        Title = title;
        Publisher = publisher;
    }

    public static LawSource Create(
        string name,
        string url,
        string type,
        DateOnly? publishedAt = null,
        string? description = null,
        string? title = null,
        string? publisher = null)
    {
        var cleanName = DomainText.Required(name, NameMaxLength, "Название источника", nameof(name));
        var cleanUrl = NormalizeUrl(url);
        var cleanType = DomainText.Required(type, TypeMaxLength, "Тип источника", nameof(type));
        var cleanDescription = DomainText.Optional(description, DescriptionMaxLength, "Описание источника", nameof(description));

        return new LawSource(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            cleanName,
            cleanUrl,
            cleanType,
            publishedAt,
            cleanDescription,
            title is null ? cleanName : DomainText.Required(title, TitleMaxLength, "Заголовок источника", nameof(title)),
            DomainText.Optional(publisher, PublisherMaxLength, "Издатель", nameof(publisher)));
    }

    public void ChangeTitle(string title) =>
        Title = DomainText.Required(title, TitleMaxLength, "Заголовок источника", nameof(title));

    public void ChangePublisher(string? publisher) =>
        Publisher = DomainText.Optional(publisher, PublisherMaxLength, "Издатель", nameof(publisher));

    public void Rename(string name)
    {
        Name = DomainText.Required(name, NameMaxLength, "Название источника", nameof(name));
    }

    public void ChangeUrl(string url)
    {
        Url = NormalizeUrl(url);
    }

    public void ChangeType(string type)
    {
        Type = DomainText.Required(type, TypeMaxLength, "Тип источника", nameof(type));
    }

    public void ChangePublishedAt(DateOnly? publishedAt)
    {
        PublishedAt = publishedAt;
    }

    public void ChangeDescription(string? description)
    {
        Description = DomainText.Optional(description, DescriptionMaxLength, "Описание источника", nameof(description));
    }

    private static string NormalizeUrl(string? url)
    {
        var cleanUrl = url?.Trim();

        if (string.IsNullOrWhiteSpace(cleanUrl))
            throw new ArgumentException("Ссылка на источник не может быть пустой.", nameof(url));

        if (cleanUrl.Length > UrlMaxLength)
            throw new ArgumentException($"Ссылка на источник не должна превышать {UrlMaxLength} символов.", nameof(url));

        if (!Uri.TryCreate(cleanUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Ссылка на источник должна быть абсолютным HTTP или HTTPS адресом.", nameof(url));

        return cleanUrl;
    }
}
