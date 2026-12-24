using Frappe.Platform.Domain;

namespace Frappe.Audit.Domain.Seals;

internal readonly record struct VerificationId(Guid Value) : IValueObject<Guid>
{
    public static VerificationId New() => new(Guid.CreateVersion7());
}
