using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.EmailChanges;

internal static class EmailChangeErrors
{
    public const string NotFoundCode = "identity.email_change.not_found";
    public const string SameCode = "identity.email_change.same_address";

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "The caller asked for no such change.");

    public static readonly Error Same = Error.BusinessRule(SameCode, "It is the address the account has already.");
}
