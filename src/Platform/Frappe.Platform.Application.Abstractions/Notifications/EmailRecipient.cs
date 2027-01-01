using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>A person reached by email.</summary>
/// <param name="Address">The address.</param>
public sealed record EmailRecipient(string Address) : Recipient
{
    /// <summary>The address as a provider takes it. One that has no such form goes as it is, for the provider to refuse.</summary>
    public string Written => DeliverableAddress.Of(Address) ?? Address;
}
