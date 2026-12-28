using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Registrations;

internal static class RegistrationErrors
{
    public const string NotFoundCode = "identity.registration.not_found";
    public const string AccountExistsCode = "identity.registration.account_exists";
    public const string LinkNotFoundCode = "identity.registration.link_not_found";

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such registration.");

    /// <summary>Only for whoever proved that the address is theirs: it says that it has an account.</summary>
    public static readonly Error AccountExists = Error.Conflict(
        AccountExistsCode,
        "This address has an account already: sign in with it."
    );

    /// <summary>The same for a link that was never sent, one that expired and one that was taken back.</summary>
    public static readonly Error LinkNotFound = Error.NotFound(LinkNotFoundCode, "This link is not good any more.");
}
