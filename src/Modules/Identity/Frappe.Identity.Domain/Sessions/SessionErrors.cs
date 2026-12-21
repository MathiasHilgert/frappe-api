using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Sessions;

internal static class SessionErrors
{
    public const string RejectedCode = "identity.sign_in.rejected";
    public const string TooManyCode = "identity.sign_in.too_many_failures";
    public const string NotFoundCode = "identity.session.not_found";

    /// <summary>The same for an address with no account and for a wrong password.</summary>
    public static readonly Error Rejected = Error.BusinessRule(RejectedCode, "The address or the password is wrong.");

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "The caller has no such session.");

    public static Error TooManyFailures(TimeSpan wait) =>
        Error.TooSoon(TooManyCode, "There were too many failures to sign in with this address from here.", wait);
}
