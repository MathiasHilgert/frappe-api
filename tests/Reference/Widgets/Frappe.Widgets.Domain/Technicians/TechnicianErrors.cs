using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Technicians;

internal static class TechnicianErrors
{
    public const string EmailTakenCode = "widgets.technician.email_taken";
    public const string BackupTakenCode = "widgets.technician.backup_taken";
    public const string AlreadyEnrolledCode = "widgets.technician.already_enrolled";
    public const string NotEnrolledCode = "widgets.technician.not_enrolled";

    public static readonly Error EmailTaken = Error.Conflict(
        EmailTakenCode,
        "Another technician already has this e-mail address."
    );

    public static readonly Error BackupTaken = Error.Conflict(
        BackupTakenCode,
        "This backup already covers for another technician."
    );

    public static readonly Error AlreadyEnrolled = Error.Conflict(
        AlreadyEnrolledCode,
        "Whoever is signed in is a technician already."
    );

    public static readonly Error NotEnrolled = Error.NotFound(
        NotEnrolledCode,
        "Whoever is signed in is not a technician."
    );
}
