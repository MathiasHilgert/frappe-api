using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Technicians;

internal readonly record struct TechnicianId(Guid Value) : IValueObject<Guid>
{
    public static TechnicianId New() => new(Guid.CreateVersion7());
}
