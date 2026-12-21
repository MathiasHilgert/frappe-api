using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>
/// No caller sees these: each would tell that an address has an account. A use case turns them into its own.
/// </summary>
internal static class SubjectErrors
{
    public const string EmailTakenCode = "identity.subject.email_taken";
    public const string ExistsCode = "identity.subject.exists";

    public const string NotFoundCode = "identity.subject.not_found";

    public static readonly Error NotFound = Error.NotFound(NotFoundCode, "There is no such subject.");

    public static readonly Error EmailTaken = Error.Conflict(EmailTakenCode, "Another account has this address.");

    public static readonly Error Exists = Error.Conflict(ExistsCode, "This subject exists already.");
}
