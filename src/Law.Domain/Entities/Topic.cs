namespace Law.Domain.Entities;

public sealed class Topic : BaseEntity
{
    public string Name { get; private set; } = null!;

    public string? Description { get; private set; }

    private Topic() { } // Для EF Core

    private Topic(string name, string? description)
        : base(Guid.NewGuid(), DateTimeOffset.UtcNow)
    {
        Name = name;
        Description = description;
    }

    public static Topic Create(string name, string? description = null)
    {
        var cleanName = NormalizeName(name);
        var cleanDescription = NormalizeOptional(description);

        return new Topic(cleanName, cleanDescription);
    }

    public void Rename(string name)
    {
        Name = NormalizeName(name);
    }

    public void ChangeDescription(string? description)
    {
        Description = NormalizeOptional(description);
    }

    private static string NormalizeName(string name)
    {
        var normalized = name?.Trim();

        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Название темы не может быть пустым.", nameof(name));

        return normalized;
    }

    private static string? NormalizeOptional(string? description)
    {
        var normalized = description?.Trim();

        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }
}
