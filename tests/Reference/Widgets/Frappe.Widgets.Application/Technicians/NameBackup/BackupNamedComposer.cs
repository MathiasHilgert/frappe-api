using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Technicians;

namespace Frappe.Widgets.Application.Technicians.NameBackup;

internal sealed class BackupNamedComposer(ITechnicianRepository technicians)
    : INotificationComposer<BackupNamedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BackupNamedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var technician = await technicians.GetAsync(new(notification.TechnicianId), cancellationToken);
        if (technician is not { Email: { } email, Backup.Email: { } backup })
            return Result.Of<Notification?>(null);

        // They named somebody else while this waited. That one has a mail of their own, and this one covers for nobody.
        if (technician.Backup.Naming != new BackupNamingId(notification.NamingId))
            return Result.Of<Notification?>(null);

        // The message belongs to no business, so it carries no language: it is the one the technician signed up in.
        return BackupNamedMail.Write(backup, email.Value, technician.Locale);
    }
}
