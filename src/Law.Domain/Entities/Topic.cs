using Law.Domain.Validation;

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
        return DomainText.Required(name, NameMaxLength, "Name", nameof(name));
    }

    private static string? NormalizeDescription(string? description)
    {
        return DomainText.Optional(description, DescriptionMaxLength, "Description", nameof(description));
    }
}
