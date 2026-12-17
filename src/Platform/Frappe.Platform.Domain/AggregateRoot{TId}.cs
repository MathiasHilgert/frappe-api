using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Domain;

/// <summary>The root of an aggregate: the only entry point to change it, and the owner of its domain events.</summary>
/// <typeparam name="TId">The typed id of the aggregate.</typeparam>
public abstract class AggregateRoot<TId>(TId id) : Entity<TId>(id), IAggregateRoot
    where TId : struct, IEquatable<TId>
{
    private readonly List<IDomainEvent> _domainEvents = [];

    /// <inheritdoc />
    public long Version { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    /// <inheritdoc />
    [SuppressMessage(
        "Design",
        "CA1033:Interface methods should be callable by child types",
        Justification = "Only the platform's unit of work clears pending events; aggregates must not be able to."
    )]
    void IAggregateRoot.ClearDomainEvents() => _domainEvents.Clear();

    [SuppressMessage(
        "Design",
        "CA1030:Use events where appropriate",
        Justification = "Raise records a domain event for the unit of work; it is not a .NET event."
    )]
    protected void Raise(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }
}
