using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Messaging;

internal sealed class PublisherInvoker<TDomainEvent, TIntegrationEvent> : IPublisherInvoker
    where TDomainEvent : IDomainEvent
    where TIntegrationEvent : class
{
    public object Map(IServiceProvider services, Type publisher, object domainEvent)
    {
        var instance =
            (IPublisher<TDomainEvent, TIntegrationEvent>)ActivatorUtilities.CreateInstance(services, publisher);
        return instance.Map((TDomainEvent)domainEvent);
    }
}
