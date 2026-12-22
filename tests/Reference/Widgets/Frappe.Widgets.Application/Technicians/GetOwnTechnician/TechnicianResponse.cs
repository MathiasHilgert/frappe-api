using Frappe.Platform.Application.Abstractions;

namespace Frappe.Widgets.Application.Technicians.GetOwnTechnician;

internal sealed record TechnicianResponse(Guid Id, string? Email, string? Backup, long Version) : IVersioned;
