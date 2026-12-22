using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Registrations;

internal readonly record struct RegistrationId(Guid Value) : IValueObject<Guid>
{
    public static RegistrationId New() => new(Guid.CreateVersion7());
}
