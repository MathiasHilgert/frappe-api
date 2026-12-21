using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.EmailChanges;

internal readonly record struct EmailChangeId(Guid Value) : IValueObject<Guid>
{
    public static EmailChangeId New() => new(Guid.CreateVersion7());
}
