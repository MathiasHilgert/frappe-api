using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Domain.Technicians.Events;

namespace Frappe.Widgets.Application.Technicians.NameBackup;

internal sealed class BackupNamedNotificationPublisher : IPublisher<BackupNamed, BackupNamedNotification>
{
    public BackupNamedNotification Map(BackupNamed domainEvent) =>
        new(domainEvent.TechnicianId.Value, domainEvent.Naming.Value);
}
