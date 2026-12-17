namespace Frappe.Platform.Domain;

/// <summary>An object with identity: two entities of the same type are equal when their ids are equal.</summary>
/// <typeparam name="TId">The typed id of the entity.</typeparam>
public abstract class Entity<TId>(TId id) : IEquatable<Entity<TId>>
    where TId : struct, IEquatable<TId>
{
    public TId Id { get; } = id;

    public bool Equals(Entity<TId>? other) => other is not null && other.GetType() == GetType() && other.Id.Equals(Id);

    public override bool Equals(object? obj) => Equals(obj as Entity<TId>);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
