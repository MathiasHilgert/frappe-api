using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Closing.MailClosingSoon;

/// <summary>Writes to each owner about the closure there is when the mail leaves. One that was opened again, or closed anew since, has more days.</summary>
internal sealed class ClosingSoonComposer(
    OwnerMails mails,
    IConsoleLinks console,
    ICurrentPrincipal caller,
    TimeProvider time
) : INotificationComposer<ClosingSoonNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        ClosingSoonNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.AboutPrimaryOwnerAsync(new(notification.PersonId), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        return found.Value is { } mail && mail.Business.Life.IsInLastWeek(time.GetUtcNow())
            ? ClosingSoonMail.Write(mail, console.Business(caller.Business()), console.Support)
            : Result.Of<Notification?>(null);
    }
}
