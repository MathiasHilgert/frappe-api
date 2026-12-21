using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Codes;

internal static class CodeErrors
{
    public const string RejectedCode = "identity.code.rejected";
    public const string ExpiredCode = "identity.code.expired";
    public const string SpentCode = "identity.code.spent";
    public const string TooSoonCode = "identity.code.too_soon";

    public static readonly Error Rejected = Error.BusinessRule(RejectedCode, "It is not the code that was sent.");

    public static readonly Error Expired = Error.BusinessRule(
        ExpiredCode,
        "The code is no longer good. Ask for another."
    );

    public static readonly Error Spent = Error.BusinessRule(
        SpentCode,
        "The code was tried too many times. Ask for another."
    );

    public static Error TooSoon(TimeSpan wait) =>
        Error.TooSoon(TooSoonCode, "A code was sent to this address a moment ago, or too many were.", wait);
}
