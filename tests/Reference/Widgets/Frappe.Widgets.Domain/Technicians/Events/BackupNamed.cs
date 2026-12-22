using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Technicians.Events;

internal sealed record BackupNamed(TechnicianId TechnicianId, BackupNamingId Naming) : IDomainEvent;
