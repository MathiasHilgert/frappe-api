using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Erasures;

internal readonly record struct ErasureId(Guid Value) : IValueObject<Guid>
{
    public static ErasureId New() => new(Guid.CreateVersion7());
}
