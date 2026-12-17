namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>A person reached by email.</summary>
/// <param name="Address">The address.</param>
public sealed record EmailRecipient(string Address) : Recipient;
