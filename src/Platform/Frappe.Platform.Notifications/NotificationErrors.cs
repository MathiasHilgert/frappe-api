using Frappe.Platform.Primitives;

namespace Frappe.Platform.Notifications;

/// <summary>Why a notification will never be sent. Trying again changes nothing.</summary>
public static class NotificationErrors
{
    public const string RejectedCode = "platform.notification.rejected";
    public const string NoChannelCode = "platform.notification.no_channel";

    /// <summary>The provider will never accept it, so it is not tried again.</summary>
    public static readonly Error Rejected = Error.BusinessRule(RejectedCode, "The provider refused the notification.");

    /// <summary>No channel reaches this kind of recipient.</summary>
    public static readonly Error NoChannel = Error.BusinessRule(
        NoChannelCode,
        "No channel reaches this kind of recipient."
    );
}
