using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Legal;

internal static class LegalErrors
{
    public const string NotFoundCode = "identity.legal_document.not_found";

    public const string OutdatedCode = "identity.legal_document.outdated";

    public const string UnknownCode = "identity.legal_document.unknown";

    public static readonly Error Unknown = Error.Validation(
        UnknownCode,
        "A document is either terms or privacy, and only one of them."
    );

    public static readonly Error NotFound = Error.NotFound(
        NotFoundCode,
        "There is no such document, or that version of it was never published."
    );

    public static readonly Error Outdated = Error.BusinessRule(
        OutdatedCode,
        "The version accepted is not the one in force. Show the current one and ask again."
    );
}
