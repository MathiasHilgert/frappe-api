namespace Frappe.Platform.Contracts;

/// <summary>Declares the event that reports the expiry of an asynchronous command carrying a deadline.</summary>
/// <typeparam name="TEvent">The expiry event.</typeparam>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ExpiresWithAttribute<TEvent> : Attribute
    where TEvent : IIntegrationEvent;
