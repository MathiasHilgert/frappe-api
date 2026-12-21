using Frappe.Platform.Domain;
using Frappe.Widgets.Domain.Technicians.Events;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Domain.Technicians;

/// <summary>
/// Somebody who calibrates widgets, for any business. They exist before the first one calls them, so they belong to
/// none, and no business reads them.
/// </summary>
internal sealed class Technician : AggregateRoot<TechnicianId>
{
    private Technician(TechnicianId id)
        : base(id) { }

    /// <summary>One per person: two technicians never share it.</summary>
    public ContactEmail? Email { get; private set; }

    /// <summary>Who answers when they cannot; none until they name somebody.</summary>
    public TechnicianBackup? Backup { get; private set; }

    /// <summary>The id is the one the person signs in with: a technician is somebody who already has an account.</summary>
    public static Technician Enroll(TechnicianId id, ContactEmail email) => new(id) { Email = email };

    public void NameBackup(ContactEmail email)
    {
        Backup = TechnicianBackup.At(email);
        Raise(new BackupNamed(Id));
    }
}
