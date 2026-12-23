using Frappe.Audit.Contracts.Events;
using Frappe.Audit.Domain.Erasures.Events;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Audit.Application.Erasures.EraseActor;

internal sealed class ActorErasedPublisher : IPublisher<ActorErased, ActorErasedV1>
{
    public ActorErasedV1 Map(ActorErased domainEvent) =>
        new(domainEvent.Kind.Value, domainEvent.Key.Value, domainEvent.ErasedAt);
}
