using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal;

/// <summary>What each document is called in the API.</summary>
internal static class LegalDocumentNames
{
    private const string Terms = "terms";
    private const string Privacy = "privacy";

    public static string Of(LegalDocumentKind kind) => kind == LegalDocumentKind.Terms ? Terms : Privacy;

    public static LegalDocumentKind? Find(string? name) =>
        name switch
        {
            Terms => LegalDocumentKind.Terms,
            Privacy => LegalDocumentKind.Privacy,
            _ => null,
        };
}
