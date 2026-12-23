using Frappe.Platform.Contracts;

namespace Frappe.Audit.Contracts.Events;

/// <summary>
/// The audit was emptied of what is personal of an actor: their name, their reasons and where they were. What they did stays,
/// with their id. It says nothing of what other modules keep of them.
/// </summary>
/// <param name="ActorType">What the audit calls that kind of actor.</param>
/// <param name="ActorId">Which one.</param>
/// <param name="ErasedAt">When.</param>
[Event("audit.actor.erased", IsGlobal = true)]
public sealed record ActorErasedV1(string ActorType, string ActorId, DateTimeOffset ErasedAt) : IIntegrationEvent;
