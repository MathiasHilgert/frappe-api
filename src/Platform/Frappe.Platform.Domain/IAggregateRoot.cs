namespace Frappe.Platform.Domain;

/// <summary>What the platform's unit of work needs from every aggregate, whatever its id type.</summary>
public interface IAggregateRoot
{
    /// <summary>The optimistic concurrency version, incremented once per unit of work that changes the aggregate.</summary>
    long Version { get; }

    /// <summary>The events raised since the aggregate was loaded, in the order they were raised.</summary>
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    /// <summary>Forgets the pending events. Called by the platform only.</summary>
    void ClearDomainEvents();
}
