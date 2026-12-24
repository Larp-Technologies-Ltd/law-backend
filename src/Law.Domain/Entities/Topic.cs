namespace Law.Domain.Entities;

public sealed class Topic : BaseEntity
{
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
        var cleanName = name?.Trim();

        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Название темы не может быть пустым.", nameof(name));

        var cleanDescription = description?.Trim();

        if (string.IsNullOrWhiteSpace(cleanDescription))
            cleanDescription = null;

        return new Topic(Guid.NewGuid(), DateTimeOffset.UtcNow, cleanName, cleanDescription);
    }

    public void Rename(string name)
    {
        var cleanName = name?.Trim();

        if (string.IsNullOrWhiteSpace(cleanName))
            throw new ArgumentException("Название темы не может быть пустым.", nameof(name));

        Name = cleanName;
    }

    public void ChangeDescription(string? description)
    {
        var cleanDescription = description?.Trim();

        Description = string.IsNullOrWhiteSpace(cleanDescription) ? null : cleanDescription;
    }
}
