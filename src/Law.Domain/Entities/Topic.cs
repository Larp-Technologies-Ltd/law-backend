namespace Law.Domain.Entities;

/// <summary>
/// Юридическая тема (тематическая рубрика документов), например «Налоговое право».
/// </summary>
public sealed class Topic : BaseEntity
{
    /// <summary>Название темы.</summary>
    public string Name { get; private set; }

    /// <summary>Необязательное описание темы.</summary>
    public string? Description { get; private set; }

    public Topic(string name, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}
