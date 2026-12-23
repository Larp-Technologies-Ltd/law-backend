namespace Law.Domain.Entities;

public abstract class BaseEntity
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public DateTimeOffset CreatedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    public override bool Equals(object? obj) =>
        obj is BaseEntity other
        && other.GetType() == GetType()
        && Id.Equals(other.Id);

    public override int GetHashCode() => Id.GetHashCode();
}
