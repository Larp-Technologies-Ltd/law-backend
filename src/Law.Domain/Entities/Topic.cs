namespace Law.Domain.Entities;

public sealed class Topic : BaseEntity
{
    public const int NameMaxLength = 256;
    public const int DescriptionMaxLength = 2048;

    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    private Topic() { }

    private Topic(Guid id, DateTimeOffset createdAtUtc, string name, string? description)
        : base(id, createdAtUtc)
    {
        Name = name;
        Description = description;
    }

    public static Topic Create(string name, string? description = null)
    {
        var cleanName = NormalizeName(name);
        var cleanDescription = NormalizeDescription(description);

        return new Topic(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanName, cleanDescription);
    }

    public void Rename(string name)
    {
        Name = NormalizeName(name);
    }

    public void ChangeDescription(string? description)
    {
        Description = NormalizeDescription(description);
    }

    private static string NormalizeName(string? name)
    {
        var cleanName = name?.Trim();

        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Название темы не может быть пустым.", nameof(name));

        if (cleanName.Length > NameMaxLength)
            throw new ArgumentException($"Название темы не должно превышать {NameMaxLength} символов.", nameof(name));

        return cleanName;
    }

    private static string? NormalizeDescription(string? description)
    {
        var cleanDescription = description?.Trim();

        if (string.IsNullOrWhiteSpace(cleanDescription))
            return null;

        if (cleanDescription.Length > DescriptionMaxLength)
            throw new ArgumentException($"Описание темы не должно превышать {DescriptionMaxLength} символов.", nameof(description));

        return cleanDescription;
    }
}
