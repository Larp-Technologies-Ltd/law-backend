namespace Law.Domain.Entities;

public abstract class BaseEntity
{
    public Guid Id { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>EF Core materialization constructor.</summary>
    protected BaseEntity()
    {
        Id = Guid.NewGuid();
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }

    /// <summary>Domain constructor: accepts already validated identity data.</summary>
    protected BaseEntity(Guid id, DateTimeOffset createdAtUtc)
    {
        Id = id;
        CreatedAtUtc = createdAtUtc;
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;

        return obj is BaseEntity other
            && other.GetType() == GetType()
            && Id.Equals(other.Id);
    }

    public override int GetHashCode() => Id.GetHashCode();
}
