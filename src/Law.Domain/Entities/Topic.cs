namespace Law.Domain.Entities;

public sealed class Topic : BaseEntity
{
    public string Name { get; private set; }

    public string? Description { get; private set; }

    public Topic(string name, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}
