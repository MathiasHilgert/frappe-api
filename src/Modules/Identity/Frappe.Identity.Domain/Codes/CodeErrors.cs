using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Codes;

internal static class CodeErrors
{
    public const string RejectedCode = "identity.code.rejected";
    public const string ExpiredCode = "identity.code.expired";
    public const string SpentCode = "identity.code.spent";
    public const string TooSoonCode = "identity.code.too_soon";
    public const string TooManyCode = "identity.code.too_many_failures";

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
        Error.TooSoon(
            TooSoonCode,
            "This address has to wait for another code: one was sent a moment ago, or there were too many.",
            wait
        );

    /// <summary>The same for an address with no account.</summary>
    public static Error TooManyFailures(TimeSpan wait) =>
        Error.TooSoon(TooManyCode, "There were too many wrong codes for this address.", wait);
}
