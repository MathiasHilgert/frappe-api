using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Technicians;

/// <summary>Who to call when a technician does not answer. Nobody covers for two of them.</summary>
internal sealed class TechnicianBackup
{
    private TechnicianBackup() { }

    public ContactEmail? Email { get; private set; }

    /// <summary>When they were named, so what is told of it is not told of whoever came after.</summary>
    public BackupNamingId? Naming { get; private set; }

    public static TechnicianBackup At(ContactEmail email) => new() { Email = email, Naming = BackupNamingId.New() };
}
