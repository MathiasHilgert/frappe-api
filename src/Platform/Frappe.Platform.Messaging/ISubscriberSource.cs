namespace Frappe.Platform.Messaging;

/// <summary>Subscribers a platform capability provides itself, besides the ones found by scanning the modules.</summary>
public interface ISubscriberSource
{
    IEnumerable<SubscriberDescriptor> Subscribers { get; }
}
