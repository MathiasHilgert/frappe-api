using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects;

internal readonly record struct SubjectId(Guid Value) : IValueObject<Guid>
{
    public static SubjectId New() => new(Guid.CreateVersion7());
}
