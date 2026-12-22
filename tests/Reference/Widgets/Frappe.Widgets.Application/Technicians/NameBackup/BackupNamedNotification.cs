using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Widgets.Application.Technicians.NameBackup;

/// <summary>Tells somebody that they cover for a technician. Neither of them belongs to a business, so it does not either.</summary>
[InternalMessage("notification.backup_named", IsGlobal = true)]
internal sealed record BackupNamedNotification(Guid TechnicianId, Guid NamingId) : INotification;
