using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Inspections;

internal readonly record struct InspectionId(Guid Value) : IValueObject<Guid>
{
    public static InspectionId New() => new(Guid.CreateVersion7());
}
