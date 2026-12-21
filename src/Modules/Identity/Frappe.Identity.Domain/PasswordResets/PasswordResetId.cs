using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.PasswordResets;

internal readonly record struct PasswordResetId(Guid Value) : IValueObject<Guid>
{
    public static PasswordResetId New() => new(Guid.CreateVersion7());
}
