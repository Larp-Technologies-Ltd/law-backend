namespace Law.Domain.Entities;

/// <summary>
/// Базовый тип всех доменных сущностей: идентичность по <see cref="Id"/>,
/// сравнение по идентичности, момент создания в UTC.
/// </summary>
public abstract class BaseEntity
{
    /// <summary>Уникальный идентификатор сущности.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Момент создания сущности в UTC.</summary>
    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is BaseEntity other
        && other.GetType() == GetType()
        && Id.Equals(other.Id);

    /// <inheritdoc/>
    public override int GetHashCode() => Id.GetHashCode();
}
