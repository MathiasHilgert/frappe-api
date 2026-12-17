using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Messaging;

/// <summary>
/// The only way a domain event leaves its module: a mapper to an integration event declared in Contracts. The
/// platform runs it inside the unit of work, before commit, and writes the result to the module's outbox.
/// </summary>
/// <typeparam name="TDomainEvent">The domain event that is published.</typeparam>
/// <typeparam name="TIntegrationEvent">The integration event, declared in the module's Contracts.</typeparam>
public interface IPublisher<in TDomainEvent, out TIntegrationEvent>
    where TDomainEvent : IDomainEvent
    where TIntegrationEvent : class
{
    /// <summary>Maps using only the domain event: data the integration event needs is added to the domain event.</summary>
    TIntegrationEvent Map(TDomainEvent domainEvent);
}
