using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Technicians;

/// <summary>One time that a technician named somebody. Naming another one is another time.</summary>
internal readonly record struct BackupNamingId(Guid Value) : IValueObject<Guid>
{
    public static BackupNamingId New() => new(Guid.CreateVersion7());
}
