namespace Frappe.Platform.Triggers;

/// <summary>One notification of a provider, as a module's webhook inbox identifies it.</summary>
/// <param name="Module">The module whose inbox holds it.</param>
/// <param name="Provider">The provider that sent it.</param>
/// <param name="NotificationId">The provider's own id of the notification.</param>
public sealed record WebhookNotification(string Module, string Provider, string NotificationId);
