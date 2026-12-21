using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Recoveries;

internal readonly record struct AccountRecoveryId(Guid Value) : IValueObject<Guid>
{
    public static AccountRecoveryId New() => new(Guid.CreateVersion7());
}
