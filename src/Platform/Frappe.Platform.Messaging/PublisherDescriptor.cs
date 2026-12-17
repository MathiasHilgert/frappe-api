namespace Frappe.Platform.Messaging;

/// <summary>A publisher found in a module's Application: which domain event it maps to which integration event.</summary>
/// <param name="Publisher">The publisher class.</param>
/// <param name="DomainEvent">The domain event it maps from.</param>
/// <param name="Message">The integration event it maps to.</param>
public sealed record PublisherDescriptor(Type Publisher, Type DomainEvent, MessageDescriptor Message)
{
    private readonly IPublisherInvoker _invoker = (IPublisherInvoker)
        Activator.CreateInstance(typeof(PublisherInvoker<,>).MakeGenericType(DomainEvent, Message.ClrType))!;

    /// <summary>Runs the publisher over a domain event. Publishers hold no state, so one is built per call.</summary>
    public object Map(IServiceProvider services, object domainEvent) => _invoker.Map(services, Publisher, domainEvent);
}
