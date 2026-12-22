using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Technicians;

internal static class TechnicianErrors
{
    public const string EmailTakenCode = "widgets.technician.email_taken";
    public const string BackupTakenCode = "widgets.technician.backup_taken";

    public static readonly Error EmailTaken = Error.Conflict(
        EmailTakenCode,
        "Another technician already has this e-mail address."
    );

    public static readonly Error BackupTaken = Error.Conflict(
        BackupTakenCode,
        "This backup already covers for another technician."
    );
}
