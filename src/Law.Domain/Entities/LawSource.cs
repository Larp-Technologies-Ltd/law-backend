namespace Law.Domain.Entities;

public sealed class LawSource : BaseEntity
{
    public const int NameMaxLength = 256;
    public const int UrlMaxLength = 2048;
    public const int TypeMaxLength = 64;
    public const int DescriptionMaxLength = 4096;

    public string Name { get; private set; } = null!;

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
        string? description)
        : base(id, createdAtUtc)
    {
        Name = name;
        Url = url;
        Type = type;
        PublishedAt = publishedAt;
        Description = description;
    }

    public static LawSource Create(
        string name,
        string url,
        string type,
        DateOnly? publishedAt = null,
        string? description = null)
    {
        var cleanName = NormalizeRequired(name, NameMaxLength, "Название источника");
        var cleanUrl = NormalizeUrl(url);
        var cleanType = NormalizeRequired(type, TypeMaxLength, "Тип источника");
        var cleanDescription = NormalizeOptional(description, DescriptionMaxLength, "Описание источника");

        return new LawSource(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            cleanName,
            cleanUrl,
            cleanType,
            publishedAt,
            cleanDescription);
    }

    public void Rename(string name)
    {
        Name = NormalizeRequired(name, NameMaxLength, "Название источника");
    }

    public void ChangeUrl(string url)
    {
        Url = NormalizeUrl(url);
    }

    public void ChangeType(string type)
    {
        Type = NormalizeRequired(type, TypeMaxLength, "Тип источника");
    }

    public void ChangePublishedAt(DateOnly? publishedAt)
    {
        PublishedAt = publishedAt;
    }

    public void ChangeDescription(string? description)
    {
        Description = NormalizeOptional(description, DescriptionMaxLength, "Описание источника");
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
