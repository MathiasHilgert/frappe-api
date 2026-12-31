using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.MailBusinessReinstated;

/// <summary>Writes to each owner, whether it works again or is still closed. One that was stopped again by then is not told as working.</summary>
internal sealed class BusinessReinstatedComposer(OwnerMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<BusinessReinstatedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BusinessReinstatedNotification notification,
        CancellationToken cancellationToken
    )
    {
        PersonId reader = new(notification.PersonId);
        var found = await mails.ToOwnerAsync(reader, reader, cancellationToken);
        if (found.IsFailure)
            return found.Error;

        return found.Value is { } mail && mail.Business.Life.State is BusinessState.Open or BusinessState.Closing
            ? BusinessReinstatedMail.Write(mail, console.Business(caller.Business()))
            : Result.Of<Notification?>(null);
    }
}
