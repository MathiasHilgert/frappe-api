using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Erasures.Events;

/// <summary>The audit keeps nothing personal of an actor any more.</summary>
[Metric("audit.actor.erased")]
internal sealed record ActorErased(AuditKey Kind, AuditKey Key, DateTimeOffset ErasedAt) : IDomainEvent;
