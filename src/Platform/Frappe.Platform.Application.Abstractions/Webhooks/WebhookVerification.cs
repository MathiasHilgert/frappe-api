namespace Frappe.Platform.Application.Abstractions.Webhooks;

/// <summary>Whether a delivery is authentic and, if it is, which notification of the provider it carries.</summary>
public readonly record struct WebhookVerification
{
    private WebhookVerification(string? notificationId) => NotificationId = notificationId;

    /// <summary>The delivery could not be verified. It is answered 401 and never stored.</summary>
    public static WebhookVerification Rejected => default;

    public bool IsVerified => NotificationId is not null;

    /// <summary>The provider's id of the notification: a delivery repeated with the same id is a duplicate.</summary>
    public string? NotificationId { get; }

    /// <summary>The signature is valid. The id must be covered by it, or anyone could replay under a new id.</summary>
    public static WebhookVerification Verified(string notificationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(notificationId);
        return new WebhookVerification(notificationId);
    }
}
