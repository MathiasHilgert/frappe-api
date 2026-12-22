using Frappe.Platform.Persistence;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Technicians;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Infrastructure.Persistence;

internal sealed class WidgetsConstraints : IConstraintErrors
{
    public const string UniqueName = "ux_widgets_name";
    public const string OneTechnicianPerPerson = "pk_technicians";
    public const string UniqueTechnicianEmail = "ix_technicians_email_lookup";
    public const string UniqueTechnicianBackup = "ix_technician_backups_email_lookup";

    public IReadOnlyDictionary<string, Error> Map { get; } =
        new Dictionary<string, Error>(StringComparer.Ordinal)
        {
            [UniqueName] = WidgetErrors.NameTaken,
            [OneTechnicianPerPerson] = TechnicianErrors.AlreadyEnrolled,
            [UniqueTechnicianEmail] = TechnicianErrors.EmailTaken,
            [UniqueTechnicianBackup] = TechnicianErrors.BackupTaken,
        };
}
