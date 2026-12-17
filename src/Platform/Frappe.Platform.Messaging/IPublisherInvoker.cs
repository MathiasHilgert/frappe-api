namespace Frappe.Platform.Messaging;

internal interface IPublisherInvoker
{
    object Map(IServiceProvider services, Type publisher, object domainEvent);
}
