using Frappe.Platform.Primitives;

namespace Frappe.Identity.Domain.Legal;

internal static class LegalErrors
{
    public const string NotFoundCode = "identity.legal_document.not_found";

    public static readonly Error NotFound = Error.NotFound(
        NotFoundCode,
        "There is no such document, or that version of it was never published."
    );
}
