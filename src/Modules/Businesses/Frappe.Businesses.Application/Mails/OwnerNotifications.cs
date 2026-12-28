using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Mails;

internal static class OwnerNotifications
{
    /// <summary>One message for each owner: the mail of one that fails is sent again alone.</summary>
    public static void SendToOwners(
        this IMessageSender sender,
        Business business,
        Func<Guid, INotification> notificationOf
    )
    {
        foreach (var owner in business.Owners)
            sender.Send(notificationOf(owner.PersonId.Value));
    }
}
