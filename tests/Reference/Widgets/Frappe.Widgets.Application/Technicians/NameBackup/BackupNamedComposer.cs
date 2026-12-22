using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;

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
        if (technician?.Backup?.Email is not { } backup)
            return Result.Of<Notification?>(null);

        return new Notification(
            new EmailRecipient(backup.Value),
            "You cover for a technician",
            "Somebody named you as their backup: their calls reach you when they do not answer."
        );
    }
}
