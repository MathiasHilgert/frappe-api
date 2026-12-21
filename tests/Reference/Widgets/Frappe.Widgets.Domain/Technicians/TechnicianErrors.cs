using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Domain.Technicians;

internal static class TechnicianErrors
{
    public const string EmailTakenCode = "widgets.technician.email_taken";

    public static readonly Error EmailTaken = Error.Conflict(
        EmailTakenCode,
        "Another technician already has this e-mail address."
    );
}
