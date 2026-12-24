using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Retention;

internal readonly record struct PurgeId(Guid Value) : IValueObject<Guid>
{
    public static PurgeId New() => new(Guid.CreateVersion7());
}
