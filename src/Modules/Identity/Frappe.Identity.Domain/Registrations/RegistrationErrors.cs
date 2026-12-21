using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Registrations;

internal static class RegistrationErrors
{
    public const string NotFoundCode = "identity.registration.not_found";

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such registration.");
}
