namespace SuperX.Domain.Common;

/// <summary>
/// Base class for everything that has an identity. Two entities are equal when they are
/// the same type and have the same <see cref="Id"/>, no matter what their other values are.
/// </summary>
public abstract class Entity
{
    // Version 7 GUIDs are time-ordered, which keeps database indexes from fragmenting.
    protected Entity() => Id = Guid.CreateVersion7();

    public Guid Id { get; private init; }

    public override bool Equals(object? obj) =>
        obj is Entity other && other.GetType() == GetType() && other.Id == Id;

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
