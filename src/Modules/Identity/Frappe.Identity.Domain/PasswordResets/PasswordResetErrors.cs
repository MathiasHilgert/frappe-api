using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.PasswordResets;

internal static class PasswordResetErrors
{
    public const string NotFoundCode = "identity.password_reset.not_found";

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such password reset.");
}
