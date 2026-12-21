using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal;

/// <summary>What each document is called in a route.</summary>
internal static class LegalDocumentNames
{
    public static LegalDocumentKind? Find(string? name) =>
        name switch
        {
            "terms" => LegalDocumentKind.Terms,
            "privacy" => LegalDocumentKind.Privacy,
            _ => null,
        };
}
