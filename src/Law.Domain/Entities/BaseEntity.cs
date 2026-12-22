namespace Law.Domain.Entities;

public abstract class BaseEntity
{
    public Guid Id { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    protected BaseEntity()
    {
        Id = Guid.NewGuid();
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }

    public override bool Equals(object? obj) =>
        obj is BaseEntity other
        && other.GetType() == GetType()
        && Id.Equals(other.Id);

    public override int GetHashCode() => Id.GetHashCode();
}
