namespace Law.Domain.Entities;

public sealed class Topic : BaseEntity
{
    public string Name { get; private set; }

    public string? Description { get; private set; }

    private Topic(string name, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public static Topic Create(string name, string? description = null) => new(name, description);
}
