using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Subjects;

internal static class AccountErrors
{
    public const string NotFoundCode = "identity.account.not_found";

    /// <summary>Not everybody who signs in is a person with an account.</summary>
    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "Whoever is signed in has no account.");
}
