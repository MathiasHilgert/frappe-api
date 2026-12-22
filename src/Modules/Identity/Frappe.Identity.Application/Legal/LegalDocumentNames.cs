using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal;

/// <summary>What each document is called in a route and in an event.</summary>
internal static class LegalDocumentNames
{
    public static string Of(LegalDocumentKind kind) =>
        kind switch
        {
            LegalDocumentKind.Terms => "terms",
            LegalDocumentKind.Privacy => "privacy",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The document has no name."),
        };

    public static LegalDocumentKind? Find(string? name) =>
        name switch
        {
            "terms" => LegalDocumentKind.Terms,
            "privacy" => LegalDocumentKind.Privacy,
            _ => null,
        };
}
