using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Sessions;

internal readonly record struct SessionId(Guid Value) : IValueObject<Guid>
{
    public static SessionId New() => new(Guid.CreateVersion7());
}
